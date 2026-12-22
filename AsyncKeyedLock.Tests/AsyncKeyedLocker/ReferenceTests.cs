// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using FluentAssertions;
using Xunit;

namespace AsyncKeyedLock.Tests.AsyncKeyedLocker;

public class ReferenceTests
{
    [Fact]
    public void MaximumReferenceCountCannotWrapAround()
    {
        using var locker = new AsyncKeyedLocker<int>();
        using var semaphore = new SemaphoreSlim(1, 1);
        var entry = new AsyncKeyedLockReleaser<int>(1, semaphore, locker._dictionary, int.MaxValue);

        Action increment = () => entry.TryAddReference();

        increment.Should().Throw<InvalidOperationException>();
        entry.ReferenceCount.Should().Be(int.MaxValue);
    }

    [Fact]
    public void ConfiguredCapacityConstructorUsesDefaultEnumEquality()
    {
        using var locker = new AsyncKeyedLocker<DayOfWeek>(options => options.MaxCount = 2, concurrencyLevel: 1, capacity: 1);
        using var first = locker.Lock(DayOfWeek.Monday);
        using var second = locker.LockOrNull((DayOfWeek)1, 0);

        second.Should().BeSameAs(first);
        locker.GetCurrentCount(DayOfWeek.Monday).Should().Be(0);
        locker.GetCurrentCount(DayOfWeek.Tuesday).Should().Be(2);
    }

#if NETFRAMEWORK
    [Fact]
    public void FrameworkDictionaryRejectsNullComparerBeforeFallback()
    {
        Action create = () => new AsyncKeyedLocker<string>(comparer: null!).Dispose();
        Action createWithCapacity = () => new AsyncKeyedLocker<string>(1, 1, comparer: null!).Dispose();

        create.Should().Throw<ArgumentNullException>().WithParameterName("comparer");
        createWithCapacity.Should().Throw<ArgumentNullException>().WithParameterName("comparer");
    }
#else
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NullComparerUsesDefaultEqualityForPooledKeys(bool specifyCapacity)
    {
        using var locker = specifyCapacity
            ? new AsyncKeyedLocker<string>(concurrencyLevel: 1, capacity: 1, comparer: null!)
            : new AsyncKeyedLocker<string>(comparer: null!);
        using var first = locker.Lock("key");
        using var same = locker.LockOrNull(new string("key".ToCharArray()), 0);
        using var different = locker.LockOrNull("KEY", 0);

        same.Should().BeNull();
        different.Should().NotBeNull();
        locker.Index.Should().HaveCount(2);
    }
#endif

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
    [InlineData(0, false, false)]
    [InlineData(0, true, false)]
    [InlineData(1, false, false)]
    [InlineData(1, true, false)]
    [InlineData(0, false, true)]
    [InlineData(0, true, true)]
    [InlineData(1, false, true)]
    [InlineData(1, true, true)]
    public void InsertionRaceJoinsWinnerOrPublishesCandidate(int poolSize, bool retireWinner, bool cancellable)
    {
        var comparer = new LookupComparer();
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(2, poolSize), comparer);
        using var source = new CancellationTokenSource();
        IDisposable? winner = null;

        // Insert X after the initial miss, when TryAdd hashes the candidate.
        // On the retry, either join X or remove it before GetOrAdd runs.
        comparer.OnHash = () => comparer.OnHash = () =>
        {
            winner = locker.Lock("X");
            if (retireWinner)
            {
                comparer.OnHash = winner.Dispose;
            }
        };

        try
        {
            using var acquired = cancellable ? locker.LockOrNull("x", 0, source.Token) : locker.LockOrNull("x", 0);
            Assert.NotNull(winner);
            Assert.NotNull(acquired);
            Assert.Equal(!retireWinner, ReferenceEquals(winner, acquired));
            Assert.Same(acquired, locker.Index["X"]);
            Assert.Equal(retireWinner ? 1 : 2, locker.Index["X"].ReferenceCount);
            Assert.Equal(retireWinner ? 1 : 0, locker.GetCurrentCount("x"));
        }
        finally
        {
            if (!retireWinner)
            {
                winner?.Dispose();
            }
        }

        Assert.Empty(locker.Index);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void InsertionRetriesWhenWinnerRetiresDuringComparison(int poolSize, bool cancellable)
    {
        var comparer = new LookupComparer();
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(poolSize: poolSize), comparer);
        using var source = new CancellationTokenSource();
        IDisposable? winner = null;

        // Make TryAdd lose, then retire the winning entry while GetOrAdd is reading its key.
        // The lookup returns a retired object, so acquiring a reference must be retried.
        comparer.OnHash = () => comparer.OnHash = () =>
        {
            winner = locker.Lock("X");
            comparer.OnHash = () => comparer.OnEquals = winner.Dispose;
        };

        using (var acquired = cancellable ? locker.LockOrNull("x", 0, source.Token) : locker.LockOrNull("x", 0))
        {
            winner.Should().NotBeNull();
            acquired.Should().NotBeNull().And.NotBeSameAs(winner);
            locker.Index["X"].Should().BeSameAs(acquired);
            locker.Index["X"].ReferenceCount.Should().Be(1);
        }

        locker.Index.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PooledCandidatesStayInactiveUntilPublished(int initialFill)
    {
        using var locker = new AsyncKeyedLocker<int>(new AsyncKeyedLockOptions(poolSize: 1, poolInitialFill: initialFill));
        var pool = locker._dictionary._pool!;
        var candidate = pool.GetObject(1);
        Assert.Equal(0, candidate.ReferenceCount);
        Assert.False(candidate.TryAddReference());
        pool.PutObject(candidate);
        using var acquired = locker.Lock(1);
        Assert.Same(candidate, acquired);
        Assert.Equal(1, candidate.ReferenceCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DistinctOrdinalStringsShareOnlyEqualKeys(bool explicitComparer)
    {
        var options = new AsyncKeyedLockOptions(2, 1);
        using var locker = explicitComparer
            ? new AsyncKeyedLocker<string>(options, StringComparer.Ordinal)
            : new AsyncKeyedLocker<string>(options);
        var key = new string('a', 64);
        var equal = new string('a', 64);
        Assert.NotSame(key, equal);
        using var first = locker.Lock(key);
        using var second = locker.LockOrNull(equal, 0);
        using var other = locker.LockOrNull(new string('A', 64), 0);
        Assert.Same(first, second);
        Assert.NotNull(other);
        Assert.NotSame(first, other);
        Assert.Equal(2, locker.Index[key].ReferenceCount);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void BoundedPoolReusesOnlyReturnedEntries(int initialFill)
    {
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(1, 2, initialFill));
        var first = locker.Lock("A");
        var second = locker.Lock("B");
        var overflow = locker.Lock("C");
        first.Dispose();
        second.Dispose();
        overflow.Dispose();

        using var next = locker.Lock("D");
        using var last = locker.Lock("E");
        using var fresh = locker.Lock("F");
        Assert.Same(second, next);
        Assert.Same(first, last);
        Assert.NotSame(overflow, fresh);
        Assert.NotSame(next, fresh);
        Assert.NotSame(last, fresh);
    }

    [Fact]
    public void DefaultGuidComparerRejectsStaleKey()
    {
        using var locker = new AsyncKeyedLocker<Guid>(new AsyncKeyedLockOptions(2, 1));
        var key = Guid.NewGuid();
        var first = locker.Lock(key);
        first.Dispose();
        using var next = locker.Lock(Guid.Empty);
        var current = locker.Index[Guid.Empty];
        Assert.Same(first, current);
        Assert.False(current.TryIncrement(key));
        Assert.Equal(1, current.ReferenceCount);
        using var second = locker.LockOrNull(Guid.Empty, 0);
        Assert.Same(current, second);
    }

    [Fact]
    public void ThrowingDefaultEqualityDropsTemporaryReference()
    {
        using var locker = new AsyncKeyedLocker<ThrowingKey>(new AsyncKeyedLockOptions(poolSize: 1));
        var key = new ThrowingKey();
        using var holder = locker.Lock(key);
        var current = locker.Index[key];
        Assert.Throws<InvalidOperationException>(() => current.TryIncrement(new ThrowingKey()));
        Assert.Equal(1, current.ReferenceCount);
    }

    private sealed class ThrowingKey : IEquatable<ThrowingKey>
    {
        public bool Equals(ThrowingKey? other) => ReferenceEquals(this, other) ? true : throw new InvalidOperationException();

        public override bool Equals(object? obj) => obj is ThrowingKey key && Equals(key);

        public override int GetHashCode() => 0;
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
