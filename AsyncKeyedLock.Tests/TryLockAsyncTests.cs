// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Xunit;
// ReSharper disable AccessToDisposedClosure
// ReSharper disable MethodSupportsCancellation

namespace AsyncKeyedLock.Tests;

public class TryLockAsyncTests
{
    private const string Key = "key";
    private const ConfigureAwaitOptions AwaitOptions = ConfigureAwaitOptions.None;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task KeyedOverloadsRunCallbacksOnlyAfterAcquiring(bool pooled)
    {
        using var locker = new AsyncKeyedLocker<string>(options => options.PoolSize = pooled ? 1 : 0);
        Func<IDisposable> acquire = () => locker.Lock(Key);
        Func<bool> isInUse = () => locker.IsInUse(Key);

        await VerifyActionAsync(acquire, isInUse, (callback, _) => locker.TryLockAsync(Key, callback!, 0));
        await VerifyTaskAsync(acquire, isInUse, (callback, _) => locker.TryLockAsync(Key, callback!, 0));
        await VerifyActionAsync(acquire, isInUse, (callback, _) => locker.TryLockAsync(Key, callback!, TimeSpan.Zero));
        await VerifyTaskAsync(acquire, isInUse, (callback, _) => locker.TryLockAsync(Key, callback!, TimeSpan.Zero));
        await VerifyActionAsync(acquire, isInUse, (callback, token) => locker.TryLockAsync(Key, callback!, 0, token), cancellable: true);
        await VerifyTaskAsync(acquire, isInUse, (callback, token) => locker.TryLockAsync(Key, callback!, 0, token), cancellable: true);
        await VerifyActionAsync(acquire, isInUse, (callback, token) => locker.TryLockAsync(Key, callback!, TimeSpan.Zero, token), cancellable: true);
        await VerifyTaskAsync(acquire, isInUse, (callback, token) => locker.TryLockAsync(Key, callback!, TimeSpan.Zero, token), cancellable: true);
        await VerifyActionAsync(acquire, isInUse, (callback, _) => locker.TryLockAsync(Key, callback!, 0, AwaitOptions));
        await VerifyTaskAsync(acquire, isInUse, (callback, _) => locker.TryLockAsync(Key, callback!, 0, AwaitOptions));
        await VerifyActionAsync(acquire, isInUse, (callback, _) => locker.TryLockAsync(Key, callback!, TimeSpan.Zero, AwaitOptions));
        await VerifyTaskAsync(acquire, isInUse, (callback, _) => locker.TryLockAsync(Key, callback!, TimeSpan.Zero, AwaitOptions));
        await VerifyActionAsync(acquire, isInUse, (callback, token) => locker.TryLockAsync(Key, callback!, 0, token, AwaitOptions), cancellable: true);
        await VerifyTaskAsync(acquire, isInUse, (callback, token) => locker.TryLockAsync(Key, callback!, 0, token, AwaitOptions), cancellable: true);
        await VerifyActionAsync(acquire, isInUse, (callback, token) => locker.TryLockAsync(Key, callback!, TimeSpan.Zero, token, AwaitOptions), cancellable: true);
        await VerifyTaskAsync(acquire, isInUse, (callback, token) => locker.TryLockAsync(Key, callback!, TimeSpan.Zero, token, AwaitOptions), cancellable: true);

        Assert.Empty(locker.Index);
    }

    [Fact]
    public async Task StripedOverloadsRunCallbacksOnlyAfterAcquiring()
    {
        using var locker = new StripedAsyncKeyedLocker<string>();
        Func<IDisposable> acquire = () => locker.Lock(Key);
        Func<bool> isInUse = () => locker.IsInUse(Key);

        await VerifyActionAsync(acquire, isInUse, (callback, _) => locker.TryLockAsync(Key, callback!, 0));
        await VerifyTaskAsync(acquire, isInUse, (callback, _) => locker.TryLockAsync(Key, callback!, 0));
        await VerifyActionAsync(acquire, isInUse, (callback, _) => locker.TryLockAsync(Key, callback!, TimeSpan.Zero));
        await VerifyTaskAsync(acquire, isInUse, (callback, _) => locker.TryLockAsync(Key, callback!, TimeSpan.Zero));
        await VerifyActionAsync(acquire, isInUse, (callback, token) => locker.TryLockAsync(Key, callback!, 0, token), cancellable: true);
        await VerifyTaskAsync(acquire, isInUse, (callback, token) => locker.TryLockAsync(Key, callback!, 0, token), cancellable: true);
        await VerifyActionAsync(acquire, isInUse, (callback, token) => locker.TryLockAsync(Key, callback!, TimeSpan.Zero, token), cancellable: true);
        await VerifyTaskAsync(acquire, isInUse, (callback, token) => locker.TryLockAsync(Key, callback!, TimeSpan.Zero, token), cancellable: true);
        await VerifyActionAsync(acquire, isInUse, (callback, _) => locker.TryLockAsync(Key, callback!, 0, AwaitOptions));
        await VerifyTaskAsync(acquire, isInUse, (callback, _) => locker.TryLockAsync(Key, callback!, 0, AwaitOptions));
        await VerifyActionAsync(acquire, isInUse, (callback, _) => locker.TryLockAsync(Key, callback!, TimeSpan.Zero, AwaitOptions));
        await VerifyTaskAsync(acquire, isInUse, (callback, _) => locker.TryLockAsync(Key, callback!, TimeSpan.Zero, AwaitOptions));
        await VerifyActionAsync(acquire, isInUse, (callback, token) => locker.TryLockAsync(Key, callback!, 0, token, AwaitOptions), cancellable: true);
        await VerifyTaskAsync(acquire, isInUse, (callback, token) => locker.TryLockAsync(Key, callback!, 0, token, AwaitOptions), cancellable: true);
        await VerifyActionAsync(acquire, isInUse, (callback, token) => locker.TryLockAsync(Key, callback!, TimeSpan.Zero, token, AwaitOptions), cancellable: true);
        await VerifyTaskAsync(acquire, isInUse, (callback, token) => locker.TryLockAsync(Key, callback!, TimeSpan.Zero, token, AwaitOptions), cancellable: true);
    }

    private static Task VerifyActionAsync(
        Func<IDisposable> acquire,
        Func<bool> isInUse,
        Func<Action?, CancellationToken, ValueTask<bool>> tryLock,
        bool cancellable = false) =>
        VerifyAsync(acquire, isInUse, tryLock, callback => callback, cancellable);

    private static Task VerifyTaskAsync(
        Func<IDisposable> acquire,
        Func<bool> isInUse,
        Func<Func<Task>?, CancellationToken, ValueTask<bool>> tryLock,
        bool cancellable = false) =>
        VerifyAsync(
            acquire,
            isInUse,
            tryLock,
            callback => () =>
            {
                callback();
                return Task.CompletedTask;
            },
            cancellable);

    private static async Task VerifyAsync<TCallback>(
        Func<IDisposable> acquire,
        Func<bool> isInUse,
        Func<TCallback?, CancellationToken, ValueTask<bool>> tryLock,
        Func<Action, TCallback> createCallback,
        bool cancellable)
        where TCallback : Delegate
    {
        int calls = 0;
        var callback = createCallback(() =>
        {
            Assert.True(isInUse());
            calls++;
        });

        using (acquire())
        {
            Assert.False(await tryLock(callback, CancellationToken.None));
            Assert.Equal(0, calls);
            Assert.True(isInUse());
        }

        if (cancellable)
        {
            var cancelled = new CancellationToken(true);
            var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tryLock(callback, cancelled).AsTask());
            Assert.Equal(cancelled, exception.CancellationToken);
            Assert.Equal(0, calls);
        }

        Assert.True(await tryLock(null, CancellationToken.None));
        Assert.True(await tryLock(callback, CancellationToken.None));
        Assert.Equal(1, calls);

        var failure = new InvalidOperationException();
        var throwingCallback = createCallback(() => throw failure);
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => tryLock(throwingCallback, CancellationToken.None).AsTask()));
        Assert.False(isInUse());
    }
}
