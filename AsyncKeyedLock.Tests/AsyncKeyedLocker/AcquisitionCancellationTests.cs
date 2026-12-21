// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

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
