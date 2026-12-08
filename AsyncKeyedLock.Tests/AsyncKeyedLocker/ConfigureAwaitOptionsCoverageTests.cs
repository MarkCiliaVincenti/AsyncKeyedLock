using FluentAssertions;
using Xunit;

namespace AsyncKeyedLock.Tests.AsyncKeyedLocker;

public class ConfigureAwaitOptionsCoverageTests
{
    [Fact]
    public async Task ConfigureAwaitOptions_LockOverloads_ShouldExecute()
    {
        using var locker = new AsyncKeyedLocker<string>();

        using (await locker.LockAsync("lock", ConfigureAwaitOptions.None)) { }
        using (await locker.LockAsync("lock-cancel", CancellationToken.None, ConfigureAwaitOptions.None)) { }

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
        using (await locker.ConditionalLockAsync("plain-true", true, ConfigureAwaitOptions.None)) { }
        (await locker.ConditionalLockAsync("token-false", false, CancellationToken.None, ConfigureAwaitOptions.None)).Should().BeNull();
        using (await locker.ConditionalLockAsync("token-true", true, CancellationToken.None, ConfigureAwaitOptions.None)) { }
        (await locker.ConditionalLockAsync("int-false", false, 0, ConfigureAwaitOptions.None)).Should().BeNull();
        using (await locker.ConditionalLockAsync("int-true", true, 0, ConfigureAwaitOptions.None)) { }
        (await locker.ConditionalLockAsync("span-false", false, TimeSpan.Zero, ConfigureAwaitOptions.None)).Should().BeNull();
        using (await locker.ConditionalLockAsync("span-true", true, TimeSpan.Zero, ConfigureAwaitOptions.None)) { }
        (await locker.ConditionalLockAsync("cancel-int-false", false, 0, new CancellationToken(true), ConfigureAwaitOptions.None)).Should().BeNull();
        (await locker.ConditionalLockAsync("cancel-span-false", false, TimeSpan.Zero, new CancellationToken(true), ConfigureAwaitOptions.None)).Should().BeNull();
    }

    [Fact]
    public async Task TimedOverloadsReturnNullWhenLockIsHeld()
    {
        using var locker = new AsyncKeyedLocker<string>();
        const string key = "held";
        const ConfigureAwaitOptions options = ConfigureAwaitOptions.None;
        var token = CancellationToken.None;

        using (await locker.LockAsync(key))
        {
            Assert.Null(await locker.LockOrNullAsync(key, 0));
            Assert.Null(await locker.LockOrNullAsync(key, TimeSpan.Zero));
            Assert.Null(await locker.LockOrNullAsync(key, 0, token));
            Assert.Null(await locker.LockOrNullAsync(key, TimeSpan.Zero, token));
            Assert.Null(await locker.LockOrNullAsync(key, 0, options));
            Assert.Null(await locker.LockOrNullAsync(key, TimeSpan.Zero, options));
            Assert.Null(await locker.LockOrNullAsync(key, 0, token, options));
            Assert.Null(await locker.LockOrNullAsync(key, TimeSpan.Zero, token, options));

            Assert.Null(await locker.ConditionalLockAsync(key, true, 0, options));
            Assert.Null(await locker.ConditionalLockAsync(key, true, TimeSpan.Zero, options));
            Assert.Null(await locker.ConditionalLockAsync(key, true, 0, token, options));
            Assert.Null(await locker.ConditionalLockAsync(key, true, TimeSpan.Zero, token, options));
        }

        using (var acquired = await locker.LockOrNullAsync(key, 0, token, options))
        {
            Assert.NotNull(acquired);
        }
        using (var acquired = await locker.LockOrNullAsync(key, TimeSpan.Zero, token, options))
        {
            Assert.NotNull(acquired);
        }

        using (var acquired = await locker.ConditionalLockAsync(key, true, 0, token, options))
        {
            Assert.NotNull(acquired);
        }
        using (var acquired = await locker.ConditionalLockAsync(key, true, TimeSpan.Zero, token, options))
        {
            Assert.NotNull(acquired);
        }

        Assert.Empty(locker.Index);
    }

    [Fact]
    public async Task CancelledAsyncOverloadsRemoveUnusedKeys()
    {
        using var locker = new AsyncKeyedLocker<string>();
        const string key = "cancelled";
        const ConfigureAwaitOptions options = ConfigureAwaitOptions.None;
        var token = new CancellationToken(true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => locker.LockAsync(key, token, options).AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => locker.ConditionalLockAsync(key, true, token, options).AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => locker.ConditionalLockAsync(key, true, 0, token, options).AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => locker.ConditionalLockAsync(key, true, TimeSpan.Zero, token, options).AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => locker.LockOrNullAsync(key, 0, token).AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => locker.LockOrNullAsync(key, TimeSpan.Zero, token).AsTask());

        Assert.Empty(locker.Index);
    }
}
