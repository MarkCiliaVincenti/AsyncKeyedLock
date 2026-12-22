// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using FluentAssertions;
using Xunit;

namespace AsyncKeyedLock.Tests.AsyncKeyedLocker;

public class CountTests
{
    [Fact]
    public void LegacyGetCountStillReportsPermitsInUse()
    {
        using var locker = new AsyncKeyedLocker<int>(new AsyncKeyedLockOptions(maxCount: 3));
        // GetCount is a compile-time error for new callers but still exists for old binaries.
        var method = locker.GetType().GetMethod("GetCount")!;
        var getCount = (Func<int, int>)method.CreateDelegate(typeof(Func<int, int>), locker);

        getCount(1).Should().Be(0);
        using (locker.Lock(1))
        {
            getCount(1).Should().Be(1);
        }

        getCount(1).Should().Be(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CountIgnoresReleaserRecycledDuringLookup(bool currentCount)
    {
        var comparer = new LookupComparer();
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(maxCount: 3, poolSize: 1), comparer);
        var holder = locker.Lock("X");
        IDisposable? first = null;
        IDisposable? second = null;

        // The dictionary has found X's node but has yet to return its value.
        comparer.OnNextComparison = () =>
        {
            holder.Dispose();
            first = locker.Lock("Y");
            second = locker.Lock("Y");
        };

        try
        {
            var count = currentCount ? locker.GetCurrentCount("x") : locker.GetRemainingCount("x");
            Assert.Same(holder, first);
            Assert.Same(holder, second);
            Assert.Equal(currentCount ? 3 : 0, count);
        }
        finally
        {
            second?.Dispose();
            first?.Dispose();
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task CountsExcludeQueuedWaiters(int poolSize)
    {
        using var locker = new AsyncKeyedLocker<int>(new AsyncKeyedLockOptions(poolSize: poolSize));
        Task<IDisposable> waiter;
        (int Remaining, int Current) counts;
        using (await locker.LockAsync(1))
        {
            waiter = locker.LockAsync(1).AsTask();
            Assert.False(waiter.IsCompleted);
            counts = (locker.GetRemainingCount(1), locker.GetCurrentCount(1));
        }

        using (await waiter)
        {
            Assert.Equal((1, 0), counts);
            Assert.Equal(1, locker.GetRemainingCount(1));
            Assert.Equal(0, locker.GetCurrentCount(1));
        }

        Assert.Equal(0, locker.GetRemainingCount(1));
        Assert.Equal(1, locker.GetCurrentCount(1));
    }

    [Fact]
    public void CountsRespectEquivalentKeys()
    {
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(maxCount: 3, poolSize: 1), StringComparer.OrdinalIgnoreCase);
        using var holder = locker.Lock("X");
        Assert.Equal(1, locker.GetRemainingCount("x"));
        Assert.Equal(2, locker.GetCurrentCount("x"));
    }

    private sealed class LookupComparer : IEqualityComparer<string>
    {
        public Action? OnNextComparison { get; set; }

        public bool Equals(string? x, string? y)
        {
            var callback = OnNextComparison;
            OnNextComparison = null;
            callback?.Invoke();
            return StringComparer.OrdinalIgnoreCase.Equals(x, y);
        }

        public int GetHashCode(string obj) => StringComparer.OrdinalIgnoreCase.GetHashCode(obj);
    }
}
