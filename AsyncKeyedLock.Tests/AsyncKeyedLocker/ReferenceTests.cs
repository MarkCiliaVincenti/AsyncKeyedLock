// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Xunit;

namespace AsyncKeyedLock.Tests.AsyncKeyedLocker;

public class ReferenceTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LastReleaseRetiresBeforeRemoval(int poolSize)
    {
        var comparer = new LookupComparer();
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(poolSize: poolSize), comparer);
        var holder = (AsyncKeyedLockReleaser<string>)locker.Lock("X");
        bool observed = false;
        comparer.OnHash = () =>
        {
            // The final release has begun removing X, but its node can still be found.
            Assert.Same(holder, locker.Index["X"]);
            Assert.Equal(0, holder.ReferenceCount);
            Assert.False(locker.IsInUse("X"));
            Assert.Equal(1, locker.GetCurrentCount("X"));
            observed = true;
        };

        holder.Dispose();
        Assert.True(observed);
        Assert.Empty(locker.Index);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LookupRetriesAfterLastReleaseAndReplacement(int poolSize)
    {
        var comparer = new LookupComparer();
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(poolSize: poolSize), comparer);
        var first = locker.Lock("X");
        IDisposable? other = null;
        IDisposable? replacement = null;
        comparer.OnEquals = () =>
        {
            first.Dispose();
            other = locker.Lock("Y");
            replacement = locker.Lock("X");
        };

        try
        {
            using var attempted = locker.LockOrNull("x", 0);
            Assert.Null(attempted);
            Assert.NotNull(other);
            Assert.Equal(poolSize != 0, ReferenceEquals(first, other));
            Assert.Same(replacement, locker.Index["X"]);
            Assert.Equal(1, locker.Index["X"].ReferenceCount);
            Assert.Equal(1, locker.Index["Y"].ReferenceCount);
        }
        finally
        {
            replacement?.Dispose();
            other?.Dispose();
        }

        Assert.Empty(locker.Index);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ConcurrentHoldersShareExactlyOneBinding(int poolSize)
    {
        const int Holders = 8;
        using var locker = new AsyncKeyedLocker<int>(new AsyncKeyedLockOptions(Holders, poolSize, 0));
        var holders = new IDisposable?[Holders];
        Parallel.For(0, Holders, i => holders[i] = locker.LockOrNull(42, 0));
        var entry = locker.Index[42];
        try
        {
            Assert.All(holders, holder => Assert.Same(entry, holder));
            Assert.Equal(Holders, entry.ReferenceCount);
            Assert.Equal(0, locker.GetCurrentCount(42));
        }
        finally
        {
            Parallel.ForEach(holders, holder => holder?.Dispose());
        }

        Assert.Equal(0, entry.ReferenceCount);
        Assert.Empty(locker.Index);
        using var next = locker.LockOrNull(43, 0);
        Assert.NotNull(next);
        Assert.Equal(1, locker.GetRemainingCount(43));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void IndexExposesLiveReleasersThroughAllViews(int poolSize)
    {
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(poolSize: poolSize), StringComparer.OrdinalIgnoreCase);
        var index = locker.Index;
        using (var holder = locker.Lock("X"))
        {
            Assert.True(index.TryGetValue("x", out var value));
            Assert.Same(holder, value);
            Assert.Same(holder, index["x"]);
            Assert.True(index.ContainsKey("x"));
            Assert.Equal("X", Assert.Single(index.Keys));
            Assert.Same(holder, Assert.Single(index.Values));
            Assert.Same(holder, Assert.Single(index).Value);
            var untyped = ((System.Collections.IEnumerable)index).GetEnumerator();
            Assert.True(untyped.MoveNext());
            Assert.Same(holder, Assert.IsType<KeyValuePair<string, AsyncKeyedLockReleaser<string>>>(untyped.Current).Value);
        }

        Assert.False(index.TryGetValue("X", out var missing));
        Assert.Null(missing);
        Assert.Throws<KeyNotFoundException>(() => index["X"]);
        Assert.Empty(index);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KeyValidationRejectsRecycledEntryEvenAfterVersionSaturates(bool saturate)
    {
        var comparer = new LookupComparer();
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(maxCount: 2, poolSize: 1), comparer);
        var pool = locker._dictionary._pool!;
        if (saturate)
        {
            var field = pool.GetType().GetField("_reuseVersion", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(field);
            field.SetValue(pool, long.MaxValue);
        }

        long version = pool.ReuseVersion;
        var holder = locker.Lock("X");
        IDisposable? other = null;
        comparer.OnEquals = () =>
        {
            holder.Dispose();
            other = locker.Lock("Y");
        };

        try
        {
            // Y has a free permit. Accepting the stale reference would silently
            // acquire that permit instead of creating a new entry for X.
            using var next = locker.LockOrNull("x", 0);
            Assert.Same(holder, other);
            Assert.NotNull(next);
            Assert.NotSame(other, next);
            Assert.Same(next, locker.Index["X"]);
            Assert.Equal(1, locker.Index["Y"].ReferenceCount);
            Assert.False(pool.UnchangedSince(version));
            Assert.Equal(saturate ? long.MaxValue : version + 1, pool.ReuseVersion);
        }
        finally
        {
            other?.Dispose();
        }
    }

    [Fact]
    public void UnrelatedPoolReturnDuringLookupStillAcceptsEquivalentKey()
    {
        var comparer = new LookupComparer();
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(maxCount: 2, poolSize: 1), comparer);
        using var first = locker.Lock("X");
        var other = locker.Lock("Y");
        comparer.OnEquals = other.Dispose;
        using var second = locker.LockOrNull("x", 0);
        Assert.Same(first, second);
        Assert.Equal(2, locker.Index["X"].ReferenceCount);
        Assert.False(locker.IsInUse("Y"));
    }

    private sealed class LookupComparer : IEqualityComparer<string>
    {
        public Action? OnHash { get; set; }
        public Action? OnEquals { get; set; }

        public bool Equals(string? x, string? y)
        {
            var callback = OnEquals;
            OnEquals = null;
            callback?.Invoke();
            return StringComparer.OrdinalIgnoreCase.Equals(x, y);
        }

        public int GetHashCode(string obj)
        {
            var callback = OnHash;
            OnHash = null;
            callback?.Invoke();
            return StringComparer.OrdinalIgnoreCase.GetHashCode(obj);
        }
    }
}
