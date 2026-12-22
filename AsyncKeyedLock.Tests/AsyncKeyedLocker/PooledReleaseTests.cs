// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reflection;
using Xunit;

namespace AsyncKeyedLock.Tests.AsyncKeyedLocker;

public class PooledReleaseTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnrelatedKeyCanBeLockedWhilePooledHolderIsReleasing(bool cancelWaiter)
    {
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(maxCount: 1, poolSize: 1));
        var holder = (AsyncKeyedLockReleaser<string>)locker.Lock("X");
        using var cancellation = new CancellationTokenSource();
        using var context = new QueuedContext();
        var timeout = TimeSpan.FromSeconds(5);
        Action? finishCancellation = null;
        if (cancelWaiter)
        {
            // Defer LockAsync's cancellation cleanup until the holder is inside Release.
            Task<IDisposable> waiter;
            var previous = SynchronizationContext.Current;
            try
            {
                SynchronizationContext.SetSynchronizationContext(context);
                waiter = locker.LockAsync("X", cancellation.Token, continueOnCapturedContext: true).AsTask();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            cancellation.Cancel();
            var cleanup = context.Take(timeout);
            Assert.Equal(2, holder.ReferenceCount);
            finishCancellation = () =>
            {
                cleanup();
                Assert.True(waiter.IsCanceled);
            };
        }

        // Hold the semaphore's own monitor to stop Release before it restores the permit.
        // The field has a different name on .NET Framework.
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var field = typeof(SemaphoreSlim).GetField("m_lockObjAndDisposed", flags)
            ?? typeof(SemaphoreSlim).GetField("m_lockObj", flags);
        var gate = field?.GetValue(holder.SemaphoreSlim);
        Assert.NotNull(gate);
        var release = new Thread(holder.Dispose);
        try
        {
            lock (gate)
            {
                release.Start();
                Assert.True(SpinWait.SpinUntil(() => release.ThreadState.HasFlag(ThreadState.WaitSleepJoin), timeout));
                finishCancellation?.Invoke();

                using var other = locker.LockOrNull("Y", 0);
                Assert.NotNull(other);
            }
        }
        finally
        {
            Assert.True(release.Join(timeout));
        }
    }

    [Theory]
    [InlineData(0, "LockOrNull")]
    [InlineData(1, "LockOrNull")]
#if NET8_0_OR_GREATER
    [InlineData(0, "ConditionalLock")]
    [InlineData(1, "ConditionalLock")]
#endif
    [InlineData(0, "TryLockAction")]
    [InlineData(1, "TryLockAction")]
    [InlineData(0, "TryLockTask")]
    [InlineData(1, "TryLockTask")]
    public async Task ComparerCancellationDuringTimeoutCleanupDropsReferenceOnce(int poolSize, string operation)
    {
        var comparer = new CleanupComparer();
        using var locker = new AsyncKeyedLocker<int>(new AsyncKeyedLockOptions(poolSize: poolSize), comparer);
        using var source = new CancellationTokenSource();
        using var context = new QueuedContext();
        var holder = await locker.LockAsync(1);
        var entry = locker.Index[1];

        // Queue the timeout continuation so the holder can release before the waiter's cleanup.
#if NET8_0_OR_GREATER
        const ConfigureAwaitOptions options = ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.ForceYielding;
        const int timeout = 0;
#else
        const bool options = true;
        const int timeout = 100;
#endif
        Task waiter;
        var previous = SynchronizationContext.Current;
        try
        {
            SynchronizationContext.SetSynchronizationContext(context);
            waiter = operation switch
            {
                "LockOrNull" => locker.LockOrNullAsync(1, timeout, source.Token, options).AsTask(),
#if NET8_0_OR_GREATER
                "ConditionalLock" => locker.ConditionalLockAsync(1, true, TimeSpan.FromMilliseconds(timeout), source.Token, options).AsTask(),
#endif
                "TryLockAction" => locker.TryLockAsync(1, () => { }, timeout, source.Token, options).AsTask(),
                "TryLockTask" => locker.TryLockAsync(1, () => Task.CompletedTask, TimeSpan.FromMilliseconds(timeout), source.Token, options).AsTask(),
                _ => throw new ArgumentOutOfRangeException(nameof(operation)),
            };
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        var cleanup = context.Take(TimeSpan.FromSeconds(5));
        holder.Dispose();
        Assert.Equal(1, entry.ReferenceCount);
        comparer.FailRemoval = true;
        cleanup();

        var exception = await Assert.ThrowsAsync<OperationCanceledException>(() => waiter);
        Assert.Same(comparer.Failure, exception);
        Assert.Equal(1, comparer.RemovalAttempts);
        Assert.Equal(0, entry.ReferenceCount);
        Assert.Equal(1, entry.SemaphoreSlim.CurrentCount);
    }

    private sealed class CleanupComparer : IEqualityComparer<int>
    {
        public OperationCanceledException Failure { get; } = new();
        public bool FailRemoval { get; set; }
        public int RemovalAttempts { get; private set; }

        public bool Equals(int x, int y) => x == y;

        public int GetHashCode(int obj)
        {
            if (FailRemoval && ++RemovalAttempts == 1)
            {
                throw Failure;
            }

            return obj;
        }
    }

    private sealed class QueuedContext : SynchronizationContext, IDisposable
    {
        private readonly BlockingCollection<Action> _callbacks = new();

        public override void Post(SendOrPostCallback d, object? state) => _callbacks.Add(() => d(state));

        public Action Take(TimeSpan timeout)
        {
            Assert.True(_callbacks.TryTake(out var callback, timeout));
            return callback;
        }

        public void Dispose() => _callbacks.Dispose();
    }
}
