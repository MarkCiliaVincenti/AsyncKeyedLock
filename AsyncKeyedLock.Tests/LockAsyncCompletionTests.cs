// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using AsyncKeyedLock.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace AsyncKeyedLock.Tests;

public class LockAsyncCompletionTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task KeyedHoldsOneReferencePerAcquisitionUntilReleased(int poolSize)
    {
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(maxCount: 2, poolSize: poolSize));
        var first = locker.LockAsync("key");
        first.IsCompletedSuccessfully.Should().BeTrue();
        using (var holder = await first)
        {
            var second = locker.LockAsync("key", continueOnCapturedContext: true);
            second.IsCompletedSuccessfully.Should().BeTrue();
            ValueTask<IDisposable> pending;
            using (await second)
            {
                pending = locker.LockAsync("key");
                pending.IsCompleted.Should().BeFalse();
                locker.Index["key"].ReferenceCount.Should().Be(3);
            }

            using (await pending)
            {
                locker.Index["key"].ReferenceCount.Should().Be(2);
                locker.GetCurrentCount("key").Should().Be(0);
            }

            locker.GetCurrentCount("key").Should().Be(1);
        }

        locker.Index.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task QueuedWaitHonoursContextCapture(bool capture)
    {
        using var striped = new StripedAsyncKeyedLocker<int>(3);
        using var keyed = new AsyncKeyedLocker<int>();
        using var nonKeyed = new AsyncNonKeyedLocker();

        await CheckAsync(() => striped.LockAsync(1, capture));
        await CheckAsync(() => keyed.LockAsync(1, capture));
        await CheckAsync(() => nonKeyed.LockAsync(capture));

        async Task CheckAsync<T>(Func<ValueTask<T>> acquire)
            where T : IDisposable
        {
            var immediate = acquire();
            immediate.IsCompletedSuccessfully.Should().BeTrue();
            var context = new TestSynchronizationContext();
            ValueTask<T> pending;
            using (await immediate)
            {
                var previous = SynchronizationContext.Current;
                try
                {
                    SynchronizationContext.SetSynchronizationContext(context);
                    pending = acquire();
                }
                finally
                {
                    SynchronizationContext.SetSynchronizationContext(previous);
                }

                pending.IsCompleted.Should().BeFalse();
            }

            using var next = await pending;
            (context.LastPostThreadId != 0).Should().Be(capture);
        }
    }

    [Fact]
    public async Task SynchronousFailuresAreDeliveredWhenAwaited()
    {
        using var keyed = new AsyncKeyedLocker<string>();
        var striped = new StripedAsyncKeyedLocker<int>(3);
        var nonKeyed = new AsyncNonKeyedLocker();
        striped.Dispose();
        nonKeyed.Dispose();

        var invalidKey = keyed.LockAsync(null!).AsTask();
        var disposedStripe = striped.LockAsync(1).AsTask();
        var disposedNonKeyed = nonKeyed.LockAsync().AsTask();

        await FluentActions.Awaiting(() => invalidKey).Should().ThrowAsync<ArgumentNullException>();
        await FluentActions.Awaiting(() => disposedStripe).Should().ThrowAsync<ObjectDisposedException>();
        await FluentActions.Awaiting(() => disposedNonKeyed).Should().ThrowAsync<ObjectDisposedException>();
        keyed.Index.Should().BeEmpty();
    }

    [Fact]
    public async Task StripedNullKeyPreservesComparerBehaviourOnAwait()
    {
        using var byDefault = new StripedAsyncKeyedLocker<string>(3);
        using var ordinal = new StripedAsyncKeyedLocker<string>(3, comparer: StringComparer.Ordinal);

        using var holder = await byDefault.LockAsync(null!);
        byDefault.IsInUse(null!).Should().BeTrue();

        var rejected = ordinal.LockAsync(null!).AsTask();
        await FluentActions.Awaiting(() => rejected).Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task ComparerCancellationIsIsolatedFromTheCaller()
    {
        var comparer = new CancellingComparer();
        using var keyed = new AsyncKeyedLocker<int>(comparer);
        using var striped = new StripedAsyncKeyedLocker<int>(3, comparer: comparer);

        var keyedWait = keyed.LockAsync(1).AsTask();
        comparer.Called.Value.Should().BeFalse();
        var stripedWait = striped.LockAsync(1).AsTask();
        comparer.Called.Value.Should().BeFalse();

        foreach (var wait in new Task[] { keyedWait, stripedWait })
        {
            wait.Status.Should().Be(TaskStatus.Canceled);
            var thrown = await FluentActions.Awaiting(() => wait).Should().ThrowAsync<OperationCanceledException>();
            thrown.Which.Should().BeSameAs(comparer.Exception);
        }
    }

    private sealed class CancellingComparer : IEqualityComparer<int>
    {
        public AsyncLocal<bool> Called { get; } = new();
        public OperationCanceledException Exception { get; } = new();

        public bool Equals(int x, int y) => x == y;

        public int GetHashCode(int obj)
        {
            Called.Value = true;
            throw Exception;
        }
    }
}
