// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Xunit;

namespace AsyncKeyedLock.Tests.AsyncKeyedLocker;

public class StaleLookupTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LookupCannotIncrementRetiredReleaser(int poolSize)
    {
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(poolSize: poolSize));
        var holder = locker.Lock("X");

        // Pause GetOrAdd between its dictionary lookup and its attempt to take a reference.
        long generation = locker._dictionary._pool?.Generation ?? 0;
        var stale = locker.Index["X"];
        holder.Dispose();

        Assert.Empty(locker.Index);
        Assert.Equal("X", stale.Key);
        var references = stale.ReferenceCount;
        Assert.False(poolSize == 0 ? stale.TryAddReference() : stale.TryIncrement(generation));
        Assert.Equal(references, stale.ReferenceCount);
    }

    [Fact]
    public void LookupCannotIncrementSameKeyBeforeReinsertion()
    {
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(poolSize: 1));
        var holder = locker.Lock("X");
        long generation = locker._dictionary._pool!.Generation;
        var stale = locker.Index["X"];
        holder.Dispose();

        // A competing GetOrAdd has rented the same object for X but could still lose TryAdd.
        var pool = locker._dictionary._pool!;
        var candidate = pool.GetObject("X");
        try
        {
            Assert.Same(stale, candidate);
            Assert.False(stale.TryIncrement(generation));
        }
        finally
        {
            pool.PutObject(candidate);
        }
    }

    [Fact]
    public void LookupCannotIncrementReleaserReusedForAnotherKey()
    {
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(poolSize: 1));
        var holder = locker.Lock("X");
        long generation = locker._dictionary._pool!.Generation;
        var stale = locker.Index["X"];
        holder.Dispose();

        // Resume the lookup for X after its old releaser has become active again for Y.
        using var other = locker.Lock("Y");
        Assert.Same(stale, other);
        Assert.False(stale.TryIncrement(generation));
        Assert.Equal(1, stale.ReferenceCount);
    }

    [Fact]
    public void StaleGenerationCannotAcquireSameKeyAfterReuse()
    {
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(poolSize: 1));
        var first = (AsyncKeyedLockReleaser<string>)locker.Lock("X");
        var pool = locker._dictionary._pool!;
        long generation = pool.Generation;
        first.Dispose();

        using var next = locker.Lock("X");
        Assert.Same(first, next);
        Assert.True(first.Generation > generation);
        Assert.False(first.TryIncrement(generation));
        Assert.Equal(1, first.ReferenceCount);
        Assert.True(locker.IsInUse("X"));
    }

    [Fact]
    public void UnrelatedReturnsDoNotInvalidateActiveBinding()
    {
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(poolSize: 2));
        using var first = (AsyncKeyedLockReleaser<string>)locker.Lock("X");
        var pool = locker._dictionary._pool!;
        long generation = pool.Generation;
        locker.Lock("Y").Dispose();
        Assert.True(pool.Generation > generation);
        Assert.True(first.TryIncrement(generation));
        first.Dispose(false);
        Assert.Equal(1, first.ReferenceCount);
    }

    [Fact]
    public void GenerationNeverWraps()
    {
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(poolSize: 1));
        var pool = locker._dictionary._pool!;
        var field = pool.GetType().GetField("_generation", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(field);
        field.SetValue(pool, long.MaxValue - 1);
        var first = (AsyncKeyedLockReleaser<string>)locker.Lock("X");
        long generation = pool.Generation;
        first.Dispose();
        using (var last = locker.Lock("Y"))
        {
            Assert.Same(first, last);
            Assert.Equal(long.MaxValue, pool.Generation);
            Assert.False(first.TryIncrement(generation));
            Assert.Equal(1, first.ReferenceCount);
        }

        using var fresh = locker.Lock("Z");
        Assert.NotSame(first, fresh);
        Assert.Equal(long.MaxValue, pool.Generation);
    }
}
