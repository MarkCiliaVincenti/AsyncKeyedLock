// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Xunit;

namespace AsyncKeyedLock.Tests.AsyncKeyedLocker;

public class TimeoutValidationTests
{
    private const string Key = "key";
    private static readonly TimeSpan Invalid = TimeSpan.FromMilliseconds(-2);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void InvalidTimeoutDoesNotCreateEntries(int poolSize)
    {
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(poolSize: poolSize));
        Assert.Throws<ArgumentOutOfRangeException>(() => locker.LockOrNull("int", -2));
        Assert.Throws<ArgumentOutOfRangeException>(() => locker.LockOrNull("span", Invalid, CancellationToken.None));
        Assert.Throws<ArgumentOutOfRangeException>(() => locker.Lock("legacy", Invalid, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => locker.TryLock("callback", () => { }, int.MinValue, CancellationToken.None));
        Assert.Throws<ArgumentOutOfRangeException>(() => locker.ConditionalLock("conditional", true, Invalid));
        Assert.Null(locker.ConditionalLock(Key, false, -2));
        Assert.Empty(locker.Index);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task InvalidTimeoutDoesNotCreateEntriesAsync(int poolSize)
    {
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(poolSize: poolSize));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.LockOrNullAsync("int", -2));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.LockOrNullAsync("span", Invalid, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.LockAsync("legacy", Invalid));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.TryLockAsync("action", () => { }, -2));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.TryLockAsync("task", () => Task.CompletedTask, Invalid, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.ConditionalLockAsync("conditional", true, -2));
        Assert.Null(await locker.ConditionalLockAsync(Key, false, Invalid));
        Assert.Empty(locker.Index);
    }

    [Fact]
    public async Task InvalidTimeoutDoesNotIncrementExistingReference()
    {
        using var locker = new AsyncKeyedLocker<string>();
        using (await locker.LockAsync(Key))
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.LockOrNullAsync(Key, Invalid));
            Assert.Equal(1, locker.Index[Key].ReferenceCount);
            Assert.Null(await locker.LockOrNullAsync(Key, 0));
        }

        Assert.Empty(locker.Index);
    }

#if NET8_0_OR_GREATER
    [Fact]
    public async Task ConfigureAwaitOverloadsRejectTimeoutBeforeLookup()
    {
        const ConfigureAwaitOptions options = ConfigureAwaitOptions.None;
        using var locker = new AsyncKeyedLocker<string>();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.LockAsync("legacy", -2, options));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.LockOrNullAsync("plain", Invalid, options));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.ConditionalLockAsync("conditional", true, -2, CancellationToken.None, options));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.TryLockAsync("callback", () => Task.CompletedTask, Invalid, options));
        Assert.Null(await locker.ConditionalLockAsync(Key, false, Invalid, options));
        Assert.Empty(locker.Index);
    }
#endif

    [Theory]
    [InlineData(-1L)]
    [InlineData(-5000L)]
    [InlineData(-9999L)]
    [InlineData(-10001L)]
    [InlineData(-15000L)]
    [InlineData(-19999L)]
    public void NegativeFractionalTimeoutIsRejectedBeforeLookup(long ticks)
    {
        using var locker = new AsyncKeyedLocker<string>();
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => locker.LockOrNull(Key, TimeSpan.FromTicks(ticks)));
        Assert.Equal("timeout", exception.ParamName);
        Assert.Empty(locker.Index);
    }

    [Fact]
    public async Task TimeSpanBoundariesMatchSemaphoreSlim()
    {
        using var locker = new AsyncKeyedLocker<string>();
        var maximum = TimeSpan.FromMilliseconds(int.MaxValue);
        foreach (var timeout in new[]
        {
            TimeSpan.MinValue, Invalid, Timeout.InfiniteTimeSpan,
            TimeSpan.Zero, TimeSpan.FromTicks(1), maximum, maximum.Add(TimeSpan.FromTicks(1)),
            maximum.Add(TimeSpan.FromTicks(TimeSpan.TicksPerMillisecond - 1)),
            maximum.Add(TimeSpan.FromMilliseconds(1)), TimeSpan.MaxValue,
        })
        {
            // Use an available semaphore so even infinite and very large waits complete immediately.
            using var semaphore = new SemaphoreSlim(1, 1);
            var expected = await Record.ExceptionAsync(async () => await semaphore.WaitAsync(timeout));
            if (expected is null)
            {
                using var lease = await locker.LockOrNullAsync(Key, timeout);
                Assert.NotNull(lease);
            }
            else
            {
                Assert.IsType<ArgumentOutOfRangeException>(expected);
                await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await locker.LockOrNullAsync(Key, timeout));
            }

            Assert.Empty(locker.Index);
        }
    }

    [Fact]
    public void LongTimeSpanUsesRuntimeLimit()
    {
        using var locker = new AsyncKeyedLocker<string>();
        var timeout = TimeSpan.FromDays(30);
#if NET10_0_OR_GREATER
        using (var lease = locker.LockOrNull(Key, timeout))
        {
            Assert.NotNull(lease);
        }
#else
        Assert.Throws<ArgumentOutOfRangeException>(() => locker.LockOrNull(Key, timeout));
#endif

        Assert.Empty(locker.Index);
    }
}
