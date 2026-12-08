// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using FluentAssertions;
using Xunit;

namespace AsyncKeyedLock.Tests.AsyncKeyedLocker;

public class ConfigureAwaitOptionsCoverageTests
{
    [Fact]
    public async Task ConfigureAwaitOptions_LockOverloads_ShouldExecute()
    {
        using var locker = new AsyncKeyedLocker<string>();

        using (await locker.LockAsync("lock", ConfigureAwaitOptions.None))
        {
        }

        using (await locker.LockAsync("lock-cancel", CancellationToken.None, ConfigureAwaitOptions.None))
        {
        }

        using (var timeout = await locker.LockAsync("timeout-int", 0, ConfigureAwaitOptions.None))
        {
            timeout.EnteredSemaphore.Should().BeTrue();
        }

        using (var timeout = await locker.LockAsync("timeout-span", TimeSpan.Zero, ConfigureAwaitOptions.None))
        {
            timeout.EnteredSemaphore.Should().BeTrue();
        }

        Func<Task> cancelledInt = async () => await locker.LockAsync("cancel-int", 0, new CancellationToken(true), ConfigureAwaitOptions.None);
        Func<Task> cancelledSpan = async () => await locker.LockAsync("cancel-span", TimeSpan.Zero, new CancellationToken(true), ConfigureAwaitOptions.None);
        await cancelledInt.Should().ThrowAsync<OperationCanceledException>();
        await cancelledSpan.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task ConfigureAwaitOptions_LockOrNullOverloads_ShouldExecute()
    {
        using var locker = new AsyncKeyedLocker<string>();

        var intLock = await locker.LockOrNullAsync("int", 0, ConfigureAwaitOptions.None);
        intLock.Should().NotBeNull();
        intLock!.Dispose();

        var spanLock = await locker.LockOrNullAsync("span", TimeSpan.Zero, ConfigureAwaitOptions.None);
        spanLock.Should().NotBeNull();
        spanLock!.Dispose();

        Func<Task> cancelledInt = async () => await locker.LockOrNullAsync("cancel-int", 0, new CancellationToken(true), ConfigureAwaitOptions.None);
        Func<Task> cancelledSpan = async () => await locker.LockOrNullAsync("cancel-span", TimeSpan.Zero, new CancellationToken(true), ConfigureAwaitOptions.None);
        await cancelledInt.Should().ThrowAsync<OperationCanceledException>();
        await cancelledSpan.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task ConfigureAwaitOptions_ConditionalLockOverloads_ShouldHonorCondition()
    {
        using var locker = new AsyncKeyedLocker<string>();

        (await locker.ConditionalLockAsync("plain-false", false, ConfigureAwaitOptions.None)).Should().BeNull();
        using (await locker.ConditionalLockAsync("plain-true", true, ConfigureAwaitOptions.None))
        {
        }

        (await locker.ConditionalLockAsync("token-false", false, CancellationToken.None, ConfigureAwaitOptions.None)).Should().BeNull();
        using (await locker.ConditionalLockAsync("token-true", true, CancellationToken.None, ConfigureAwaitOptions.None))
        {
        }

        (await locker.ConditionalLockAsync("int-false", false, 0, ConfigureAwaitOptions.None)).Should().BeNull();
        using (await locker.ConditionalLockAsync("int-true", true, 0, ConfigureAwaitOptions.None))
        {
        }

        (await locker.ConditionalLockAsync("span-false", false, TimeSpan.Zero, ConfigureAwaitOptions.None)).Should().BeNull();
        using (await locker.ConditionalLockAsync("span-true", true, TimeSpan.Zero, ConfigureAwaitOptions.None))
        {
        }

        (await locker.ConditionalLockAsync("cancel-int-false", false, 0, new CancellationToken(true), ConfigureAwaitOptions.None)).Should().BeNull();
        (await locker.ConditionalLockAsync("cancel-span-false", false, TimeSpan.Zero, new CancellationToken(true), ConfigureAwaitOptions.None)).Should().BeNull();
    }

    [Fact]
    public async Task TimedOverloadsReturnNullWhenLockIsHeld()
    {
        using var locker = new AsyncKeyedLocker<string>();
        const string Key = "held";
        const ConfigureAwaitOptions Options = ConfigureAwaitOptions.None;
        var token = CancellationToken.None;

        using (await locker.LockAsync(Key))
        {
            Assert.Null(await locker.LockOrNullAsync(Key, 0));
            Assert.Null(await locker.LockOrNullAsync(Key, TimeSpan.Zero));
            Assert.Null(await locker.LockOrNullAsync(Key, 0, token));
            Assert.Null(await locker.LockOrNullAsync(Key, TimeSpan.Zero, token));
            Assert.Null(await locker.LockOrNullAsync(Key, 0, Options));
            Assert.Null(await locker.LockOrNullAsync(Key, TimeSpan.Zero, Options));
            Assert.Null(await locker.LockOrNullAsync(Key, 0, token, Options));
            Assert.Null(await locker.LockOrNullAsync(Key, TimeSpan.Zero, token, Options));

            Assert.Null(await locker.ConditionalLockAsync(Key, true, 0, Options));
            Assert.Null(await locker.ConditionalLockAsync(Key, true, TimeSpan.Zero, Options));
            Assert.Null(await locker.ConditionalLockAsync(Key, true, 0, token, Options));
            Assert.Null(await locker.ConditionalLockAsync(Key, true, TimeSpan.Zero, token, Options));
        }

        using (var acquired = await locker.LockOrNullAsync(Key, 0, token, Options))
        {
            Assert.NotNull(acquired);
        }

        using (var acquired = await locker.LockOrNullAsync(Key, TimeSpan.Zero, token, Options))
        {
            Assert.NotNull(acquired);
        }

        using (var acquired = await locker.ConditionalLockAsync(Key, true, 0, token, Options))
        {
            Assert.NotNull(acquired);
        }

        using (var acquired = await locker.ConditionalLockAsync(Key, true, TimeSpan.Zero, token, Options))
        {
            Assert.NotNull(acquired);
        }

        Assert.Empty(locker.Index);
    }

    [Fact]
    public async Task CancelledAsyncOverloadsRemoveUnusedKeys()
    {
        using var locker = new AsyncKeyedLocker<string>();
        const string Key = "cancelled";
        const ConfigureAwaitOptions Options = ConfigureAwaitOptions.None;
        var token = new CancellationToken(true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => locker.LockAsync(Key, token, Options).AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => locker.ConditionalLockAsync(Key, true, token, Options).AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => locker.ConditionalLockAsync(Key, true, 0, token, Options).AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => locker.ConditionalLockAsync(Key, true, TimeSpan.Zero, token, Options).AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => locker.LockOrNullAsync(Key, 0, token).AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => locker.LockOrNullAsync(Key, TimeSpan.Zero, token).AsTask());

        Assert.Empty(locker.Index);
    }
}
