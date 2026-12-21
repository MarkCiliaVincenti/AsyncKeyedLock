// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Xunit;

namespace AsyncKeyedLock.Tests;

public class StripedAndNonKeyedTimeoutTests
{
    private const string Key = "key";

    [Fact]
    public void StripedRejectsInvalidMilliseconds()
    {
        using var locker = new StripedAsyncKeyedLocker<string>(1);
        Assert.Throws<ArgumentOutOfRangeException>(() => locker.LockOrNull(Key, -2));
        Assert.Throws<ArgumentOutOfRangeException>(() => locker.Lock(Key, int.MinValue, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => locker.TryLock(Key, () => { }, -2));
        Assert.Null(locker.ConditionalLock(Key, false, -2));
        using var lease = locker.LockOrNull(Key, 0);
        Assert.NotNull(lease);
    }

    [Fact]
    public void NonKeyedRejectsInvalidMilliseconds()
    {
        using var locker = new AsyncNonKeyedLocker();
        Assert.Throws<ArgumentOutOfRangeException>(() => locker.LockOrNull(-2));
        Assert.Throws<ArgumentOutOfRangeException>(() => locker.Lock(int.MinValue, out _));
        Assert.Null(locker.ConditionalLock(false, -2));
        using var lease = locker.LockOrNull(0);
        Assert.NotNull(lease);
    }

    [Fact]
    public async Task StripedRejectsInvalidMillisecondsAsync()
    {
        using var locker = new StripedAsyncKeyedLocker<string>(1);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.LockOrNullAsync(Key, -2));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.LockAsync(Key, -2));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.TryLockAsync(Key, () => Task.CompletedTask, -2));
#if NET8_0_OR_GREATER
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.ConditionalLockAsync(Key, true, -2, ConfigureAwaitOptions.None));
        Assert.Null(await locker.ConditionalLockAsync(Key, false, -2, ConfigureAwaitOptions.None));
#endif
        using var lease = await locker.LockOrNullAsync(Key, 0);
        Assert.NotNull(lease);
    }

    [Fact]
    public async Task NonKeyedRejectsInvalidMillisecondsAsync()
    {
        using var locker = new AsyncNonKeyedLocker();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.LockOrNullAsync(-2));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.LockAsync(-2));
#if NET8_0_OR_GREATER
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.ConditionalLockAsync(true, -2, ConfigureAwaitOptions.None));
        Assert.Null(await locker.ConditionalLockAsync(false, -2, ConfigureAwaitOptions.None));
#endif
        using var lease = await locker.LockOrNullAsync(0);
        Assert.NotNull(lease);
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(-15000L)]
    public void StripedRejectsNegativeFractions(long ticks)
    {
        using var locker = new StripedAsyncKeyedLocker<string>(1);
        var timeout = TimeSpan.FromTicks(ticks);
        Assert.Throws<ArgumentOutOfRangeException>(() => locker.LockOrNull(Key, timeout));
        Assert.Throws<ArgumentOutOfRangeException>(() => locker.Lock(Key, timeout, CancellationToken.None, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => locker.TryLock(Key, () => { }, timeout));
        Assert.Null(locker.ConditionalLock(Key, false, timeout));
        using var lease = locker.LockOrNull(Key, Timeout.InfiniteTimeSpan);
        Assert.NotNull(lease);
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(-15000L)]
    public void NonKeyedRejectsNegativeFractions(long ticks)
    {
        using var locker = new AsyncNonKeyedLocker();
        var timeout = TimeSpan.FromTicks(ticks);
        Assert.Throws<ArgumentOutOfRangeException>(() => locker.LockOrNull(timeout));
        Assert.Throws<ArgumentOutOfRangeException>(() => locker.Lock(timeout, CancellationToken.None, out _));
        Assert.Null(locker.ConditionalLock(false, timeout));
        using var lease = locker.LockOrNull(Timeout.InfiniteTimeSpan);
        Assert.NotNull(lease);
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(-15000L)]
    public async Task StripedRejectsNegativeFractionsAsync(long ticks)
    {
        using var locker = new StripedAsyncKeyedLocker<string>(1);
        var timeout = TimeSpan.FromTicks(ticks);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.LockOrNullAsync(Key, timeout, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.LockAsync(Key, timeout));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.TryLockAsync(Key, () => Task.CompletedTask, timeout));
#if NET8_0_OR_GREATER
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.ConditionalLockAsync(Key, true, timeout, ConfigureAwaitOptions.None));
        Assert.Null(await locker.ConditionalLockAsync(Key, false, timeout, ConfigureAwaitOptions.None));
#endif
        using var lease = await locker.LockOrNullAsync(Key, TimeSpan.Zero);
        Assert.NotNull(lease);
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(-15000L)]
    public async Task NonKeyedRejectsNegativeFractionsAsync(long ticks)
    {
        using var locker = new AsyncNonKeyedLocker();
        var timeout = TimeSpan.FromTicks(ticks);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.LockOrNullAsync(timeout, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.LockAsync(timeout));
#if NET8_0_OR_GREATER
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.ConditionalLockAsync(true, timeout, ConfigureAwaitOptions.None));
        Assert.Null(await locker.ConditionalLockAsync(false, timeout, ConfigureAwaitOptions.None));
#endif
        using var lease = await locker.LockOrNullAsync(TimeSpan.Zero);
        Assert.NotNull(lease);
    }
}
