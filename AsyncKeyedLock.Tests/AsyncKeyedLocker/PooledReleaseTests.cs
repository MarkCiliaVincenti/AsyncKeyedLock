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
