// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if NET8_0_OR_GREATER
using Xunit;

namespace AsyncKeyedLock.Tests;

public class ConfigureAwaitOptionsValidationTests
{
    private const string Key = "key";
    private const ConfigureAwaitOptions Unknown = (ConfigureAwaitOptions)8;

    [Fact]
    public async Task KeyedCanceledWaitCannotReturnAReleaser()
    {
        using var locker = new AsyncKeyedLocker<string>();
        using var holder = await locker.LockAsync(Key);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await locker.LockAsync(Key, new CancellationToken(true), ConfigureAwaitOptions.SuppressThrowing));
        Assert.Equal(1, locker.Index[Key].ReferenceCount);
        Assert.Null(await locker.LockOrNullAsync(Key, 0));
    }

    [Fact]
    public async Task StripedCanceledWaitCannotReturnAReleaser()
    {
        using var locker = new StripedAsyncKeyedLocker<string>(1);
        using var holder = await locker.LockAsync(Key);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await locker.LockAsync(Key, new CancellationToken(true), ConfigureAwaitOptions.SuppressThrowing));
        Assert.Null(await locker.LockOrNullAsync(Key, 0));
    }

    [Fact]
    public async Task NonKeyedCanceledWaitCannotReturnAReleaser()
    {
        using var locker = new AsyncNonKeyedLocker();
        using var holder = await locker.LockAsync();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await locker.LockAsync(new CancellationToken(true), ConfigureAwaitOptions.SuppressThrowing));
        Assert.Null(await locker.LockOrNullAsync(0));
    }

    [Theory]
    [InlineData(ConfigureAwaitOptions.SuppressThrowing)]
    [InlineData(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ForceYielding)]
    [InlineData(Unknown)]
    public async Task KeyedInvalidOptionsLeaveNoEntry(ConfigureAwaitOptions options)
    {
        using var locker = new AsyncKeyedLocker<string>();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await locker.LockOrNullAsync(Key, 0, options));
        Assert.Empty(locker.Index);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await locker.TryLockAsync(Key, () => Task.CompletedTask, TimeSpan.Zero, options));
        Assert.Empty(locker.Index);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await locker.ConditionalLockAsync(Key, true, options));
        Assert.Empty(locker.Index);
    }

    [Theory]
    [InlineData(ConfigureAwaitOptions.SuppressThrowing)]
    [InlineData(Unknown)]
    public async Task StripedInvalidOptionsLeavePermitAvailable(ConfigureAwaitOptions options)
    {
        using var locker = new StripedAsyncKeyedLocker<string>(1);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await locker.LockOrNullAsync(Key, TimeSpan.Zero, options));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await locker.TryLockAsync(Key, () => { }, 0, options));
        using var next = await locker.LockOrNullAsync(Key, 0);
        Assert.NotNull(next);
    }

    [Theory]
    [InlineData(ConfigureAwaitOptions.SuppressThrowing)]
    [InlineData(Unknown)]
    public async Task NonKeyedInvalidOptionsLeavePermitAvailable(ConfigureAwaitOptions options)
    {
        using var locker = new AsyncNonKeyedLocker();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await locker.LockOrNullAsync(0, CancellationToken.None, options));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await locker.ConditionalLockAsync(true, TimeSpan.Zero, options));
        using var next = await locker.LockOrNullAsync(0);
        Assert.NotNull(next);
    }

    [Theory]
    [InlineData(ConfigureAwaitOptions.None)]
    [InlineData(ConfigureAwaitOptions.ContinueOnCapturedContext)]
    [InlineData(ConfigureAwaitOptions.ForceYielding)]
    [InlineData(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.ForceYielding)]
    public async Task SupportedOptionsAllowAcquisition(ConfigureAwaitOptions options)
    {
        using var keyed = new AsyncKeyedLocker<string>();
        using var striped = new StripedAsyncKeyedLocker<string>(1);
        using var nonKeyed = new AsyncNonKeyedLocker();
        using var first = await keyed.LockAsync(Key, options);
        using var second = await striped.LockOrNullAsync(Key, 0, options);
        using var third = await nonKeyed.ConditionalLockAsync(true, options);
        Assert.NotNull(second);
        Assert.NotNull(third);
    }
}
#endif
