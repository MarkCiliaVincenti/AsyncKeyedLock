// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using FluentAssertions;
using Xunit;

namespace AsyncKeyedLock.Tests.AsyncKeyedLocker;

public class AcquisitionCancellationTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PreCancelledCallsSkipLookupAndResetEntered(int poolSize)
    {
        var comparer = new CallbackComparer();
        using var locker = new AsyncKeyedLocker<int>(new AsyncKeyedLockOptions(poolSize: poolSize), comparer);
        var token = new CancellationToken(true);
        var calls = 0;
        comparer.OnHash = () => calls++;

        var exception = Assert.Throws<OperationCanceledException>(() => locker.Lock(1, token));
        Assert.Equal(token, exception.CancellationToken);
        Assert.Throws<OperationCanceledException>(() => locker.LockOrNull(1, 0, token));
        Assert.Throws<OperationCanceledException>(() => locker.TryLock(1, () => calls++, TimeSpan.Zero, token));
        bool entered = true;
        Assert.Throws<OperationCanceledException>(() => locker.Lock(1, Timeout.Infinite, token, out entered));
        Assert.False(entered);
        entered = true;
        Assert.Throws<OperationCanceledException>(() => locker.Lock(1, TimeSpan.Zero, token, out entered));
        Assert.False(entered);
        Assert.Null(locker.ConditionalLock(1, false, token));
        Assert.Equal(0, calls);
        Assert.Empty(locker.Index);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task PreCancelledAsyncCallsSkipLookupAndPreserveToken(int poolSize)
    {
        var comparer = new CallbackComparer();
        using var locker = new AsyncKeyedLocker<int>(new AsyncKeyedLockOptions(poolSize: poolSize), comparer);
        var token = new CancellationToken(true);
        var calls = 0;
        comparer.OnHash = () => calls++;

        var exception = await Assert.ThrowsAsync<TaskCanceledException>(() => locker.LockAsync(1, token).AsTask());
        Assert.Equal(token, exception.CancellationToken);
        await Assert.ThrowsAsync<TaskCanceledException>(() => locker.LockAsync(1, 0, token).AsTask());
        await Assert.ThrowsAsync<TaskCanceledException>(() => locker.LockOrNullAsync(1, TimeSpan.Zero, token).AsTask());
        await Assert.ThrowsAsync<TaskCanceledException>(() => locker.TryLockAsync(1, () => calls++, 0, token).AsTask());
        Assert.Null(await locker.ConditionalLockAsync(1, false, token));
#if NET8_0_OR_GREATER
        const ConfigureAwaitOptions options = ConfigureAwaitOptions.ForceYielding;
        await Assert.ThrowsAsync<TaskCanceledException>(() => locker.ConditionalLockAsync(1, true, 0, token, options).AsTask());
        await Assert.ThrowsAsync<TaskCanceledException>(() => locker.TryLockAsync(1, () => Task.CompletedTask, TimeSpan.Zero, token, options).AsTask());
#endif
        Assert.Equal(0, calls);
        Assert.Empty(locker.Index);
    }

    [Fact]
    public void ValidationPrecedesCancellation()
    {
        using var locker = new AsyncKeyedLocker<string>();
        var token = new CancellationToken(true);
        Assert.Throws<ArgumentNullException>(() => locker.Lock(null!, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => locker.LockOrNull("key", -2, token));
        Assert.Null(locker.ConditionalLock("key", false, -2, token));
    }

    [Fact]
    public async Task AsyncValidationPrecedesCancellation()
    {
        using var locker = new AsyncKeyedLocker<string>();
        var token = new CancellationToken(true);
        await Assert.ThrowsAsync<ArgumentNullException>(() => locker.LockAsync(null!, token).AsTask());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => locker.LockOrNullAsync("key", -2, token).AsTask());
#if NET8_0_OR_GREATER
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            locker.LockAsync("key", token, ConfigureAwaitOptions.SuppressThrowing).AsTask());
#endif
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    public async Task CancellationDuringRetryReturnsUnpublishedCandidate(int poolSize, bool asyncWait)
    {
        var comparer = new CallbackComparer();
        using var locker = new AsyncKeyedLocker<int>(new AsyncKeyedLockOptions(poolSize: poolSize), comparer);
        using var source = new CancellationTokenSource();
        var holder = await locker.LockAsync(1);
        var spare = await locker.LockAsync(2);
        spare.Dispose();

        // Pause the final removal while the retired entry is still visible to lookups.
        var removing = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var resume = new ManualResetEventSlim();
        comparer.OnHash = () =>
        {
            removing.SetResult(true);
            if (!resume.Wait(TimeSpan.FromSeconds(10)))
            {
                throw new TimeoutException();
            }
        };
        var release = Task.Run(holder.Dispose);
        try
        {
            await removing.Task;
            int attempts = 0;
            comparer.OnHash = () =>
            {
                // Let the initial lookup and failed insertion finish before cancelling inside a retry.
                if (++attempts == 4)
                {
                    source.Cancel();
                }
                else if (attempts > 8)
                {
                    throw new InvalidOperationException("The acquisition kept retrying after cancellation.");
                }
            };

            IDisposable? TrySynchronously() => locker.LockOrNull(1, 0, source.Token);
            OperationCanceledException exception;
            if (asyncWait)
            {
                exception = await Assert.ThrowsAsync<TaskCanceledException>(() => locker.LockOrNullAsync(1, 0, source.Token).AsTask());
            }
            else
            {
                exception = Assert.Throws<OperationCanceledException>(TrySynchronously);
            }

            Assert.Equal(source.Token, exception.CancellationToken);
            comparer.OnHash = null;
            using var next = await locker.LockAsync(3);
            if (poolSize != 0)
            {
                Assert.Same(spare, next);
            }
        }
        finally
        {
            resume.Set();
            await release;
        }

        Assert.Empty(locker.Index);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void CancellationDuringLookupReleasesSynchronousWaitReference(int poolSize)
    {
        var comparer = new CallbackComparer();
        using var locker = new AsyncKeyedLocker<int>(new AsyncKeyedLockOptions(poolSize: poolSize), comparer);
        int calls = 0;
        bool entered = true;

        Check(token => locker.Lock(1, token));
        Check(token => locker.LockOrNull(1, 0, token));
        Check(token => locker.LockOrNull(1, TimeSpan.Zero, token));
        Check(token => locker.TryLock(1, () => calls++, 0, token));
        Check(token => locker.TryLock(1, () => calls++, TimeSpan.Zero, token));
        calls.Should().Be(0);

        Check(token => locker.Lock(1, Timeout.Infinite, token, out entered));
        entered.Should().BeFalse();
        entered = true;
        Check(token => locker.Lock(1, TimeSpan.Zero, token, out entered));
        entered.Should().BeFalse();

        void Check(Action<CancellationToken> acquire)
        {
            using var source = new CancellationTokenSource();
            // Cancel after the early token check but before SemaphoreSlim.Wait.
            comparer.OnHash = source.Cancel;
            Action wait = () => acquire(source.Token);
            wait.Should().Throw<OperationCanceledException>().Which.CancellationToken.Should().Be(source.Token);
            comparer.OnHash = null;
            locker.Index.Should().BeEmpty();
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task CancellingQueuedWaitLeavesOnlyTheHolderReference(int poolSize)
    {
        using var locker = new AsyncKeyedLocker<int>(new AsyncKeyedLockOptions(poolSize: poolSize));
        int calls = 0;
        Action action = () => calls++;
        Func<Task> callback = () =>
        {
            calls++;
            return Task.CompletedTask;
        };
        const int timeout = Timeout.Infinite;
        var span = Timeout.InfiniteTimeSpan;

        using (await locker.LockAsync(1))
        {
            await CheckAsync(token => locker.LockAsync(1, token).AsTask());
            await CheckAsync(token => locker.LockAsync(1, timeout, token).AsTask());
            await CheckAsync(token => locker.LockAsync(1, span, token).AsTask());
            await CheckAsync(token => locker.LockOrNullAsync(1, timeout, token).AsTask());
            await CheckAsync(token => locker.LockOrNullAsync(1, span, token).AsTask());
            await CheckAsync(token => locker.TryLockAsync(1, action, timeout, token).AsTask());
            await CheckAsync(token => locker.TryLockAsync(1, action, span, token).AsTask());
            await CheckAsync(token => locker.TryLockAsync(1, callback, timeout, token).AsTask());
            await CheckAsync(token => locker.TryLockAsync(1, callback, span, token).AsTask());
#if NET8_0_OR_GREATER
            const ConfigureAwaitOptions options = ConfigureAwaitOptions.None;
            await CheckAsync(token => locker.LockAsync(1, token, options).AsTask());
            await CheckAsync(token => locker.LockAsync(1, timeout, token, options).AsTask());
            await CheckAsync(token => locker.LockAsync(1, span, token, options).AsTask());
            await CheckAsync(token => locker.LockOrNullAsync(1, timeout, token, options).AsTask());
            await CheckAsync(token => locker.LockOrNullAsync(1, span, token, options).AsTask());
            await CheckAsync(token => locker.TryLockAsync(1, action, timeout, token, options).AsTask());
            await CheckAsync(token => locker.TryLockAsync(1, action, span, token, options).AsTask());
            await CheckAsync(token => locker.TryLockAsync(1, callback, timeout, token, options).AsTask());
            await CheckAsync(token => locker.TryLockAsync(1, callback, span, token, options).AsTask());
            await CheckAsync(token => locker.ConditionalLockAsync(1, true, token, options).AsTask());
            await CheckAsync(token => locker.ConditionalLockAsync(1, true, timeout, token, options).AsTask());
            await CheckAsync(token => locker.ConditionalLockAsync(1, true, span, token, options).AsTask());
#endif
        }

        calls.Should().Be(0);
        locker.Index.Should().BeEmpty();

        async Task CheckAsync(Func<CancellationToken, Task> acquire)
        {
            using var source = new CancellationTokenSource();
            var pending = acquire(source.Token);
            pending.IsCompleted.Should().BeFalse();
            locker.Index[1].ReferenceCount.Should().Be(2);
#if NET8_0_OR_GREATER
            await source.CancelAsync();
#else
            source.Cancel();
#endif

            Func<Task> wait = () => pending;
            var exception = await wait.Should().ThrowWithinAsync<OperationCanceledException>(TimeSpan.FromSeconds(5));
            exception.Which.CancellationToken.Should().Be(source.Token);
            locker.Index[1].ReferenceCount.Should().Be(1);
            locker.GetCurrentCount(1).Should().Be(0);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task TimedOutCancellableWaitDropsOnlyItsOwnReference(int poolSize)
    {
        using var locker = new AsyncKeyedLocker<int>(new AsyncKeyedLockOptions(poolSize: poolSize));
        using var source = new CancellationTokenSource();
        using (await locker.LockAsync(1))
        {
            (await locker.LockOrNullAsync(1, 0, source.Token)).Should().BeNull();
            locker.Index[1].ReferenceCount.Should().Be(1);
            (await locker.LockOrNullAsync(1, TimeSpan.Zero, source.Token)).Should().BeNull();
            locker.Index[1].ReferenceCount.Should().Be(1);
            locker.GetCurrentCount(1).Should().Be(0);
        }

        locker.Index.Should().BeEmpty();
    }

    [Fact]
    public async Task LegacyTimedWaitsDistinguishCancellationFromSuccessfulEntry()
    {
        using var locker = new AsyncKeyedLocker<int>();
        var cancelled = new CancellationToken(true);
        Func<Task> wait = () => locker.LockAsync(1, TimeSpan.Zero, cancelled).AsTask();
        await wait.Should().ThrowAsync<OperationCanceledException>();
        locker.Index.Should().BeEmpty();

        using (var first = await locker.LockAsync(1, 0, CancellationToken.None))
        {
            first.EnteredSemaphore.Should().BeTrue();
            using var second = await locker.LockAsync(1, TimeSpan.Zero, CancellationToken.None);
            second.EnteredSemaphore.Should().BeFalse();
        }

        locker.Index.Should().BeEmpty();
    }

    private sealed class CallbackComparer : IEqualityComparer<int>
    {
        public Action? OnHash { get; set; }

        public bool Equals(int x, int y) => x == y;

        public int GetHashCode(int obj)
        {
            OnHash?.Invoke();
            return obj;
        }
    }
}
