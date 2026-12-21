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
        var stale = locker._dictionary["X"];
        holder.Dispose();

        Assert.Empty(locker.Index);
        Assert.Equal("X", stale.Releaser.Key);
        var references = stale.Releaser.ReferenceCount;
        Assert.False(stale.TryAddReference());
        Assert.Equal(references, stale.Releaser.ReferenceCount);
    }

    [Fact]
    public void LookupCannotIncrementSameKeyBeforeReinsertion()
    {
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(poolSize: 1));
        var holder = locker.Lock("X");
        var stale = locker._dictionary["X"];
        holder.Dispose();

        // A competing GetOrAdd has rented the same object for X but could still lose TryAdd.
        var pool = locker._dictionary._pool!;
        var candidate = pool.GetObject("X");
        try
        {
            Assert.Same(stale.Releaser, candidate);
            var unpublished = candidate.CreateEntry();
            Assert.False(stale.TryAddReference());
            Assert.NotEqual(stale.Generation, unpublished.Generation);
            candidate.DropReference();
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
        var stale = locker._dictionary["X"];
        holder.Dispose();

        // Resume the lookup for X after its old releaser has become active again for Y.
        using var other = locker.Lock("Y");
        Assert.Same(stale.Releaser, other);
        Assert.False(stale.TryAddReference());
        Assert.Equal(1, stale.Releaser.ReferenceCount);
    }

    [Fact]
    public void StaleGenerationCannotAcquireSameKeyAfterReuse()
    {
        using var locker = new AsyncKeyedLocker<int>(new AsyncKeyedLockOptions(poolSize: 1));
        var holder = locker.Lock(1);
        var stale = locker._dictionary[1];
        holder.Dispose();
        using var next = locker.Lock(1);
        Assert.Same(stale.Releaser, next);
        Assert.False(stale.IsActive);
        Assert.False(stale.TryAddReference());
        Assert.True(locker._dictionary[1].IsActive);
        Assert.Equal(1, stale.Releaser.ReferenceCount);
    }

    [Fact]
    public void ExhaustedGenerationIsNeverReused()
    {
        using var locker = new AsyncKeyedLocker<int>(new AsyncKeyedLockOptions(poolSize: 1));
        var pool = locker._dictionary._pool!;
        var candidate = pool.GetObject(1);
        var state = typeof(AsyncKeyedLockReleaser<int>).GetField("_state", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(state);
        state.SetValue(candidate, (long)(int.MaxValue - 1) << 32);
        pool.PutObject(candidate);
        using (var last = locker.Lock(1))
        {
            Assert.Same(candidate, last);
            Assert.Equal(int.MaxValue, locker._dictionary[1].Generation);
        }

        using var fresh = locker.Lock(1);
        Assert.NotSame(candidate, fresh);
        Assert.Equal(0, candidate.ReferenceCount);
    }
}
