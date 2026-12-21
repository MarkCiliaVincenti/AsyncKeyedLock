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
        var stale = locker.Index["X"];
        holder.Dispose();

        Assert.Empty(locker.Index);
        Assert.Equal("X", stale.Key);
        var references = stale.ReferenceCount;
        Assert.False(poolSize == 0 ? stale.TryIncrementNoPooling() : stale.TryIncrement("X"));
        Assert.Equal(references, stale.ReferenceCount);
    }

    [Fact]
    public void LookupCannotIncrementSameKeyBeforeReinsertion()
    {
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(poolSize: 1));
        var holder = locker.Lock("X");
        var stale = locker.Index["X"];
        holder.Dispose();

        // A competing GetOrAdd has rented the same object for X but could still lose TryAdd.
        var pool = locker._dictionary._pool!;
        var candidate = pool.GetObject("X");
        try
        {
            Assert.Same(stale, candidate);
            Assert.False(stale.TryIncrement("X"));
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
        var stale = locker.Index["X"];
        holder.Dispose();

        // Resume the lookup for X after its old releaser has become active again for Y.
        using var other = locker.Lock("Y");
        Assert.Same(stale, other);
        Assert.False(stale.TryIncrement("X"));
        Assert.Equal(1, stale.ReferenceCount);
    }
}
