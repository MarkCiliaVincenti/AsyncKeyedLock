// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace AsyncKeyedLock;

/// <summary>
/// Represents a thread-safe keyed locker that allows you to lock based on a key (keyed semaphores), only allowing a specified number of concurrent threads that share the same key.
/// </summary>
/// <typeparam name="TKey">The type of key used to identify a lock.</typeparam>
public sealed class AsyncKeyedLocker<TKey> : IDisposable
    where TKey : notnull
{
    private int _disposed;

#pragma warning disable SA1401 // Fields should be private
    internal readonly AsyncKeyedLockDictionary<TKey> _dictionary;
#pragma warning restore SA1401 // Fields should be private

    /// <summary>
    /// Initializes a new instance of the <see cref="AsyncKeyedLocker{TKey}" /> class, sets the <see cref="SemaphoreSlim"/> initial count to 1, has the default concurrency level, has the default initial capacity, and uses the default comparer for the key type.
    /// </summary>
    public AsyncKeyedLocker()
    {
        _dictionary = new AsyncKeyedLockDictionary<TKey>(AsyncKeyedLockOptions.Default);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AsyncKeyedLocker{TKey}" /> class, uses the specified <see cref="AsyncKeyedLockOptions"/>, has the default concurrency level, has the default initial capacity, and uses the default comparer for the key type.
    /// </summary>
    /// <param name="options">The <see cref="AsyncKeyedLockOptions"/> to use.</param>
    /// <exception cref="ArgumentOutOfRangeException">Parameter is out of range.</exception>
    public AsyncKeyedLocker(AsyncKeyedLockOptions options)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        _dictionary = new AsyncKeyedLockDictionary<TKey>(options);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AsyncKeyedLocker{TKey}" /> class, uses the specified <see cref="AsyncKeyedLockOptions"/>, has the default concurrency level, has the default initial capacity, and uses the default comparer for the key type.
    /// </summary>
    /// <param name="options">The <see cref="AsyncKeyedLockOptions"/> to use.</param>
    /// <exception cref="ArgumentOutOfRangeException">Parameter is out of range.</exception>
    public AsyncKeyedLocker(Action<AsyncKeyedLockOptions> options)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        var optionsParam = new AsyncKeyedLockOptions();
        options(optionsParam);

        _dictionary = new AsyncKeyedLockDictionary<TKey>(optionsParam);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AsyncKeyedLocker{TKey}" /> class, sets the <see cref="SemaphoreSlim"/> initial count to 1, has the default concurrency level, has the default initial capacity, and uses the specified <see cref="IEqualityComparer{TKey}"/>.
    /// </summary>
    /// <param name="comparer">The equality comparison implementation to use when comparing keys.</param>
    /// <exception cref="ArgumentNullException"><paramref name="comparer"/> is null.</exception>
    public AsyncKeyedLocker(IEqualityComparer<TKey> comparer)
    {
        _dictionary = new AsyncKeyedLockDictionary<TKey>(AsyncKeyedLockOptions.Default, comparer);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AsyncKeyedLocker{TKey}" /> class, uses the specified <see cref="AsyncKeyedLockOptions"/>, has the default concurrency level, has the default initial capacity, and uses the specified <see cref="IEqualityComparer{TKey}"/>.
    /// </summary>
    /// <param name="options">The <see cref="AsyncKeyedLockOptions"/> to use.</param>
    /// <param name="comparer">The equality comparison implementation to use when comparing keys.</param>
    /// <exception cref="ArgumentOutOfRangeException">Parameter is out of range.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="comparer"/> is null.</exception>
    public AsyncKeyedLocker(AsyncKeyedLockOptions options, IEqualityComparer<TKey> comparer)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        _dictionary = new AsyncKeyedLockDictionary<TKey>(options, comparer);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AsyncKeyedLocker{TKey}" /> class, uses the specified <see cref="AsyncKeyedLockOptions"/>, has the default concurrency level, has the default initial capacity, and uses the specified <see cref="IEqualityComparer{TKey}"/>.
    /// </summary>
    /// <param name="options">The <see cref="AsyncKeyedLockOptions"/> to use.</param>
    /// <param name="comparer">The equality comparison implementation to use when comparing keys.</param>
    /// <exception cref="ArgumentOutOfRangeException">Parameter is out of range.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="comparer"/> is null.</exception>
    public AsyncKeyedLocker(Action<AsyncKeyedLockOptions> options, IEqualityComparer<TKey> comparer)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        var optionsParam = new AsyncKeyedLockOptions();
        options(optionsParam);

        _dictionary = new AsyncKeyedLockDictionary<TKey>(optionsParam, comparer);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AsyncKeyedLocker{TKey}" /> class, sets the <see cref="SemaphoreSlim"/> initial count to 1, has the specified concurrency level and capacity, and uses the default comparer for the key type.
    /// </summary>
    /// <param name="concurrencyLevel">The estimated number of threads that will update the <see cref="AsyncKeyedLocker{TKey}"/> concurrently.</param>
    /// <param name="capacity">The initial number of elements that the <see cref="AsyncKeyedLocker{TKey}"/> can contain.</param>
    /// <exception cref="ArgumentOutOfRangeException">Parameter is out of range.</exception>
    public AsyncKeyedLocker(int concurrencyLevel, int capacity)
    {
        _dictionary = new AsyncKeyedLockDictionary<TKey>(AsyncKeyedLockOptions.Default, concurrencyLevel, capacity);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AsyncKeyedLocker{TKey}" /> class, uses the specified <see cref="AsyncKeyedLockOptions"/>, has the specified concurrency level and capacity, and uses the default comparer for the key type.
    /// </summary>
    /// <param name="options">The <see cref="AsyncKeyedLockOptions"/> to use.</param>
    /// <param name="concurrencyLevel">The estimated number of threads that will update the <see cref="AsyncKeyedLocker{TKey}"/> concurrently.</param>
    /// <param name="capacity">The initial number of elements that the <see cref="AsyncKeyedLocker{TKey}"/> can contain.</param>
    /// <exception cref="ArgumentOutOfRangeException">Parameter is out of range.</exception>
    public AsyncKeyedLocker(AsyncKeyedLockOptions options, int concurrencyLevel, int capacity)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        _dictionary = new AsyncKeyedLockDictionary<TKey>(options, concurrencyLevel, capacity);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AsyncKeyedLocker{TKey}" /> class, uses the specified <see cref="AsyncKeyedLockOptions"/>, has the specified concurrency level and capacity, and uses the default comparer for the key type.
    /// </summary>
    /// <param name="options">The <see cref="AsyncKeyedLockOptions"/> to use.</param>
    /// <param name="concurrencyLevel">The estimated number of threads that will update the <see cref="AsyncKeyedLocker{TKey}"/> concurrently.</param>
    /// <param name="capacity">The initial number of elements that the <see cref="AsyncKeyedLocker{TKey}"/> can contain.</param>
    /// <exception cref="ArgumentOutOfRangeException">Parameter is out of range.</exception>
    public AsyncKeyedLocker(Action<AsyncKeyedLockOptions> options, int concurrencyLevel, int capacity)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        var optionsParam = new AsyncKeyedLockOptions();
        options(optionsParam);

        _dictionary = new AsyncKeyedLockDictionary<TKey>(optionsParam, concurrencyLevel, capacity);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AsyncKeyedLocker{TKey}" /> class, uses the specified <see cref="SemaphoreSlim"/> initial count, has the specified concurrency level and capacity, and uses the default comparer for the key type.
    /// </summary>
    /// <param name="concurrencyLevel">The estimated number of threads that will update the <see cref="AsyncKeyedLocker{TKey}"/> concurrently.</param>
    /// <param name="capacity">The initial number of elements that the <see cref="AsyncKeyedLocker{TKey}"/> can contain.</param>
    /// <param name="comparer">The equality comparison implementation to use when comparing keys.</param>
    /// <exception cref="ArgumentOutOfRangeException">Parameter is out of range.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="comparer"/> is null.</exception>
    public AsyncKeyedLocker(int concurrencyLevel, int capacity, IEqualityComparer<TKey> comparer)
    {
        _dictionary = new AsyncKeyedLockDictionary<TKey>(AsyncKeyedLockOptions.Default, concurrencyLevel, capacity, comparer);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AsyncKeyedLocker{TKey}" /> class, uses the specified <see cref="AsyncKeyedLockOptions"/>, has the specified concurrency level and capacity, and uses the default comparer for the key type.
    /// </summary>
    /// <param name="options">The <see cref="AsyncKeyedLockOptions"/> to use.</param>
    /// <param name="concurrencyLevel">The estimated number of threads that will update the <see cref="AsyncKeyedLocker{TKey}"/> concurrently.</param>
    /// <param name="capacity">The initial number of elements that the <see cref="AsyncKeyedLocker{TKey}"/> can contain.</param>
    /// <param name="comparer">The equality comparison implementation to use when comparing keys.</param>
    /// <exception cref="ArgumentOutOfRangeException">Parameter is out of range.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="comparer"/> is null.</exception>
    public AsyncKeyedLocker(AsyncKeyedLockOptions options, int concurrencyLevel, int capacity, IEqualityComparer<TKey> comparer)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        _dictionary = new AsyncKeyedLockDictionary<TKey>(options, concurrencyLevel, capacity, comparer);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AsyncKeyedLocker{TKey}" /> class, uses the specified <see cref="AsyncKeyedLockOptions"/>, has the specified concurrency level and capacity, and uses the default comparer for the key type.
    /// </summary>
    /// <param name="options">The <see cref="AsyncKeyedLockOptions"/> to use.</param>
    /// <param name="concurrencyLevel">The estimated number of threads that will update the <see cref="AsyncKeyedLocker{TKey}"/> concurrently.</param>
    /// <param name="capacity">The initial number of elements that the <see cref="AsyncKeyedLocker{TKey}"/> can contain.</param>
    /// <param name="comparer">The equality comparison implementation to use when comparing keys.</param>
    /// <exception cref="ArgumentOutOfRangeException">Parameter is out of range.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="comparer"/> is null.</exception>
    public AsyncKeyedLocker(Action<AsyncKeyedLockOptions> options, int concurrencyLevel, int capacity, IEqualityComparer<TKey> comparer)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        var optionsParam = new AsyncKeyedLockOptions();
        options(optionsParam);

        _dictionary = new AsyncKeyedLockDictionary<TKey>(optionsParam, concurrencyLevel, capacity, comparer);
    }

    /// <summary>
    /// Gets a read-only index of objects held by <see cref="AsyncKeyedLocker{TKey}"/>.
    /// </summary>
    public IReadOnlyDictionary<TKey, AsyncKeyedLockReleaser<TKey>> Index => _dictionary;

    /// <summary>
    /// Gets the maximum number of requests for the semaphore that can be granted concurrently. Defaults to 1.
    /// </summary>
    public int MaxCount => _dictionary.MaxCount;

    /// <summary>
    /// Provider for <see cref="AsyncKeyedLockReleaser{TKey}"/>.
    /// </summary>
    /// <param name="key">The key for which a releaser should be obtained.</param>
    /// <returns>A created or retrieved <see cref="AsyncKeyedLockReleaser{TKey}"/>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public AsyncKeyedLockReleaser<TKey> GetOrAdd(TKey key) => _dictionary.GetOrAdd(key);

    #region Synchronous

    /// <summary>
    /// Synchronously lock based on a key.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <returns>A disposable value.</returns>
    public IDisposable Lock(TKey key)
    {
        var releaser = GetOrAdd(key);
        releaser.SemaphoreSlim.Wait();
        return releaser;
    }

    /// <summary>
    /// Synchronously lock based on a key, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <returns>A disposable value.</returns>
    public IDisposable Lock(TKey key, CancellationToken cancellationToken)
    {
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken) ?? throw new OperationCanceledException(cancellationToken);
        try
        {
            releaser.SemaphoreSlim.Wait(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        return releaser;
    }

    /// <summary>
    /// Synchronously lock based on a key, setting a limit for the number of milliseconds to wait.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="entered">An out parameter showing whether or not the semaphore was entered.</param>
    /// <returns>A disposable value.</returns>
    [Obsolete("Use LockOrNull method instead as it is more performant.")]
    public IDisposable Lock(TKey key, int millisecondsTimeout, out bool entered)
    {
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = GetOrAdd(key);
        if (millisecondsTimeout == Timeout.Infinite)
        {
            entered = true;
            releaser.SemaphoreSlim.Wait();
            return releaser;
        }

        entered = releaser.SemaphoreSlim.Wait(millisecondsTimeout);
        return new AsyncKeyedLockTimeoutReleaser<TKey>(entered, releaser);
    }

    /// <summary>
    /// Synchronously lock based on a key, setting a limit for the <see cref="TimeSpan"/> to wait.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="entered">An out parameter showing whether or not the semaphore was entered.</param>
    /// <returns>A disposable value.</returns>
    [Obsolete("Use LockOrNull method instead as it is more performant.")]
    public IDisposable Lock(TKey key, TimeSpan timeout, out bool entered)
    {
        TimeoutValidation.Validate(timeout);
        var releaser = GetOrAdd(key);
        if (timeout.TotalMilliseconds == Timeout.Infinite)
        {
            entered = true;
            releaser.SemaphoreSlim.Wait();
            return releaser;
        }

        entered = releaser.SemaphoreSlim.Wait(timeout);
        return new AsyncKeyedLockTimeoutReleaser<TKey>(entered, releaser);
    }

    /// <summary>
    /// Synchronously lock based on a key, setting a limit for the number of milliseconds to wait, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="entered">An out parameter showing whether or not the semaphore was entered.</param>
    /// <returns>A disposable value.</returns>
    [Obsolete("Use LockOrNull method instead as it is more performant.")]
    public IDisposable Lock(TKey key, int millisecondsTimeout, CancellationToken cancellationToken, out bool entered)
    {
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            entered = false;
            throw new OperationCanceledException(cancellationToken);
        }

        try
        {
            if (millisecondsTimeout == Timeout.Infinite)
            {
                entered = true;
                releaser.SemaphoreSlim.Wait(cancellationToken);
                return releaser;
            }

            entered = releaser.SemaphoreSlim.Wait(millisecondsTimeout, cancellationToken);
            return new AsyncKeyedLockTimeoutReleaser<TKey>(entered, releaser);
        }
        catch (OperationCanceledException)
        {
            entered = false;
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }
    }

    /// <summary>
    /// Synchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="entered">An out parameter showing whether or not the semaphore was entered.</param>
    /// <returns>A disposable value.</returns>
    [Obsolete("Use LockOrNull method instead as it is more performant.")]
    public IDisposable Lock(TKey key, TimeSpan timeout, CancellationToken cancellationToken, out bool entered)
    {
        TimeoutValidation.Validate(timeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            entered = false;
            throw new OperationCanceledException(cancellationToken);
        }

        try
        {
            if (timeout.TotalMilliseconds == Timeout.Infinite)
            {
                entered = true;
                releaser.SemaphoreSlim.Wait(cancellationToken);
                return releaser;
            }

            entered = releaser.SemaphoreSlim.Wait(timeout, cancellationToken);
            return new AsyncKeyedLockTimeoutReleaser<TKey>(entered, releaser);
        }
        catch (OperationCanceledException)
        {
            entered = false;
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }
    }

    /// <summary>
    /// Synchronously lock based on a key, setting a limit for the number of milliseconds to wait.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public IDisposable? LockOrNull(TKey key, int millisecondsTimeout)
    {
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = GetOrAdd(key);
        if (releaser.SemaphoreSlim.Wait(millisecondsTimeout))
        {
            return releaser;
        }

        _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
        return null;
    }

    /// <summary>
    /// Synchronously lock based on a key, setting a limit for the <see cref="TimeSpan"/> to wait.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public IDisposable? LockOrNull(TKey key, TimeSpan timeout)
    {
        TimeoutValidation.Validate(timeout);
        var releaser = GetOrAdd(key);
        if (releaser.SemaphoreSlim.Wait(timeout))
        {
            return releaser;
        }

        _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
        return null;
    }

    /// <summary>
    /// Synchronously lock based on a key, setting a limit for the number of milliseconds to wait, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public IDisposable? LockOrNull(TKey key, int millisecondsTimeout, CancellationToken cancellationToken)
    {
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken) ?? throw new OperationCanceledException(cancellationToken);
        try
        {
            if (releaser.SemaphoreSlim.Wait(millisecondsTimeout, cancellationToken))
            {
                return releaser;
            }
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
        return null;
    }

    /// <summary>
    /// Synchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public IDisposable? LockOrNull(TKey key, TimeSpan timeout, CancellationToken cancellationToken)
    {
        TimeoutValidation.Validate(timeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken) ?? throw new OperationCanceledException(cancellationToken);
        try
        {
            if (releaser.SemaphoreSlim.Wait(timeout, cancellationToken))
            {
                return releaser;
            }
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
        return null;
    }
    #endregion Synchronous

    #region SynchronousTry

    /// <summary>
    /// Synchronously lock based on a key, setting a limit for the number of milliseconds to wait, and if not timed out, scynchronously execute an action and release.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="action">The synchronous action.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public bool TryLock(TKey key, Action action, int millisecondsTimeout)
    {
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = GetOrAdd(key);
        if (!releaser.SemaphoreSlim.Wait(millisecondsTimeout))
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (action is not null)
            {
                action();
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }

    /// <summary>
    /// Synchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, and if not timed out, scynchronously execute an action and release.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="action">The synchronous action.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public bool TryLock(TKey key, Action action, TimeSpan timeout)
    {
        TimeoutValidation.Validate(timeout);
        var releaser = GetOrAdd(key);
        if (!releaser.SemaphoreSlim.Wait(timeout))
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (action is not null)
            {
                action();
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }

    /// <summary>
    /// Synchronously lock based on a key, setting a limit for the number of milliseconds to wait, and if not timed out, scynchronously execute an action and release, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="action">The synchronous action.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public bool TryLock(TKey key, Action action, int millisecondsTimeout, CancellationToken cancellationToken)
    {
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken) ?? throw new OperationCanceledException(cancellationToken);
        bool entered;
        try
        {
            entered = releaser.SemaphoreSlim.Wait(millisecondsTimeout, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        if (!entered)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (action is not null)
            {
                action();
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }

    /// <summary>
    /// Synchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, and if not timed out, scynchronously execute an action and release, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="action">The synchronous action.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public bool TryLock(TKey key, Action action, TimeSpan timeout, CancellationToken cancellationToken)
    {
        TimeoutValidation.Validate(timeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken) ?? throw new OperationCanceledException(cancellationToken);
        bool entered;
        try
        {
            entered = releaser.SemaphoreSlim.Wait(timeout, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        if (!entered)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (action is not null)
            {
                action();
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }
    #endregion SynchronousTry

    #region AsynchronousTry

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait, and if not timed out, scynchronously execute an action and release.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="action">The synchronous action.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public async ValueTask<bool> TryLockAsync(TKey key, Action action, int millisecondsTimeout, bool continueOnCapturedContext = false)
    {
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = GetOrAdd(key);
        if (!await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout).ConfigureAwait(continueOnCapturedContext))
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (action is not null)
            {
                action();
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait, and if not timed out, ascynchronously execute a <see cref="Func{Task}"/> and release.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="task">The asynchronous task.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public async ValueTask<bool> TryLockAsync(TKey key, Func<Task> task, int millisecondsTimeout, bool continueOnCapturedContext = false)
    {
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = GetOrAdd(key);
        if (!await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout).ConfigureAwait(continueOnCapturedContext))
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (task is not null)
            {
                await task().ConfigureAwait(continueOnCapturedContext);
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, and if not timed out, scynchronously execute an action and release.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="action">The synchronous action.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public async ValueTask<bool> TryLockAsync(TKey key, Action action, TimeSpan timeout, bool continueOnCapturedContext = false)
    {
        TimeoutValidation.Validate(timeout);
        var releaser = GetOrAdd(key);
        if (!await releaser.SemaphoreSlim.WaitAsync(timeout).ConfigureAwait(continueOnCapturedContext))
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (action is not null)
            {
                action();
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, and if not timed out, ascynchronously execute a <see cref="Func{Task}"/> and release.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="task">The asynchronous task.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public async ValueTask<bool> TryLockAsync(TKey key, Func<Task> task, TimeSpan timeout, bool continueOnCapturedContext = false)
    {
        TimeoutValidation.Validate(timeout);
        var releaser = GetOrAdd(key);
        if (!await releaser.SemaphoreSlim.WaitAsync(timeout).ConfigureAwait(continueOnCapturedContext))
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (task is not null)
            {
                await task().ConfigureAwait(continueOnCapturedContext);
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait, and if not timed out, scynchronously execute an action and release, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="action">The synchronous action.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public async ValueTask<bool> TryLockAsync(TKey key, Action action, int millisecondsTimeout, CancellationToken cancellationToken, bool continueOnCapturedContext = false)
    {
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<bool>(cancellationToken).ConfigureAwait(continueOnCapturedContext);
        }

        bool entered;
        try
        {
            entered = await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout, cancellationToken).ConfigureAwait(continueOnCapturedContext);
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        if (!entered)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (action is not null)
            {
                action();
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait, and if not timed out, ascynchronously execute a <see cref="Func{Task}"/> and release, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="task">The asynchronous task.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public async ValueTask<bool> TryLockAsync(TKey key, Func<Task> task, int millisecondsTimeout, CancellationToken cancellationToken, bool continueOnCapturedContext = false)
    {
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<bool>(cancellationToken).ConfigureAwait(continueOnCapturedContext);
        }

        bool entered;
        try
        {
            entered = await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout, cancellationToken).ConfigureAwait(continueOnCapturedContext);
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        if (!entered)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (task is not null)
            {
                await task().ConfigureAwait(continueOnCapturedContext);
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, and if not timed out, scynchronously execute an action and release, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="action">The synchronous action.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public async ValueTask<bool> TryLockAsync(TKey key, Action action, TimeSpan timeout, CancellationToken cancellationToken, bool continueOnCapturedContext = false)
    {
        TimeoutValidation.Validate(timeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<bool>(cancellationToken).ConfigureAwait(continueOnCapturedContext);
        }

        bool entered;
        try
        {
            entered = await releaser.SemaphoreSlim.WaitAsync(timeout, cancellationToken).ConfigureAwait(continueOnCapturedContext);
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        if (!entered)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (action is not null)
            {
                action();
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, and if not timed out, ascynchronously execute a <see cref="Func{Task}"/> and release, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="task">The asynchronous task.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public async ValueTask<bool> TryLockAsync(TKey key, Func<Task> task, TimeSpan timeout, CancellationToken cancellationToken, bool continueOnCapturedContext = false)
    {
        TimeoutValidation.Validate(timeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<bool>(cancellationToken).ConfigureAwait(continueOnCapturedContext);
        }

        bool entered;
        try
        {
            entered = await releaser.SemaphoreSlim.WaitAsync(timeout, cancellationToken).ConfigureAwait(continueOnCapturedContext);
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        if (!entered)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (task is not null)
            {
                await task().ConfigureAwait(continueOnCapturedContext);
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }
    #endregion AsynchronousTry

    #region AsynchronousTryNet8.0
#if NET8_0_OR_GREATER
#pragma warning disable CA1068 // CancellationToken parameters must come last
    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait, and if not timed out, scynchronously execute an action and release.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="action">The synchronous action.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public async ValueTask<bool> TryLockAsync(TKey key, Action action, int millisecondsTimeout, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = GetOrAdd(key);
        if (!await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout).ConfigureAwait(configureAwaitOptions))
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (action is not null)
            {
                action();
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait, and if not timed out, ascynchronously execute a <see cref="Func{Task}"/> and release.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="task">The asynchronous task.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public async ValueTask<bool> TryLockAsync(TKey key, Func<Task> task, int millisecondsTimeout, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = GetOrAdd(key);
        if (!await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout).ConfigureAwait(configureAwaitOptions))
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (task is not null)
            {
                await task().ConfigureAwait(configureAwaitOptions);
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, and if not timed out, scynchronously execute an action and release.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="action">The synchronous action.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public async ValueTask<bool> TryLockAsync(TKey key, Action action, TimeSpan timeout, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        TimeoutValidation.Validate(timeout);
        var releaser = GetOrAdd(key);
        if (!await releaser.SemaphoreSlim.WaitAsync(timeout).ConfigureAwait(configureAwaitOptions))
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (action is not null)
            {
                action();
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, and if not timed out, ascynchronously execute a <see cref="Func{Task}"/> and release.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="task">The asynchronous task.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public async ValueTask<bool> TryLockAsync(TKey key, Func<Task> task, TimeSpan timeout, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        TimeoutValidation.Validate(timeout);
        var releaser = GetOrAdd(key);
        if (!await releaser.SemaphoreSlim.WaitAsync(timeout).ConfigureAwait(configureAwaitOptions))
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (task is not null)
            {
                await task().ConfigureAwait(configureAwaitOptions);
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait, and if not timed out, scynchronously execute an action and release, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="action">The synchronous action.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public async ValueTask<bool> TryLockAsync(TKey key, Action action, int millisecondsTimeout, CancellationToken cancellationToken, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<bool>(cancellationToken).ConfigureAwait(configureAwaitOptions);
        }

        bool entered;
        try
        {
            entered = await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout, cancellationToken).ConfigureAwait(configureAwaitOptions);
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        if (!entered)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (action is not null)
            {
                action();
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait, and if not timed out, ascynchronously execute a <see cref="Func{Task}"/> and release, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="task">The asynchronous task.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public async ValueTask<bool> TryLockAsync(TKey key, Func<Task> task, int millisecondsTimeout, CancellationToken cancellationToken, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<bool>(cancellationToken).ConfigureAwait(configureAwaitOptions);
        }

        bool entered;
        try
        {
            entered = await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout, cancellationToken).ConfigureAwait(configureAwaitOptions);
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        if (!entered)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (task is not null)
            {
                await task().ConfigureAwait(configureAwaitOptions);
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, and if not timed out, scynchronously execute an action and release, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="action">The synchronous action.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public async ValueTask<bool> TryLockAsync(TKey key, Action action, TimeSpan timeout, CancellationToken cancellationToken, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        TimeoutValidation.Validate(timeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<bool>(cancellationToken).ConfigureAwait(configureAwaitOptions);
        }

        bool entered;
        try
        {
            entered = await releaser.SemaphoreSlim.WaitAsync(timeout, cancellationToken).ConfigureAwait(configureAwaitOptions);
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        if (!entered)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (action is not null)
            {
                action();
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, and if not timed out, ascynchronously execute a <see cref="Func{Task}"/> and release, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="task">The asynchronous task.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>False if timed out, true if it successfully entered.</returns>
    public async ValueTask<bool> TryLockAsync(TKey key, Func<Task> task, TimeSpan timeout, CancellationToken cancellationToken, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        TimeoutValidation.Validate(timeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<bool>(cancellationToken).ConfigureAwait(configureAwaitOptions);
        }

        bool entered;
        try
        {
            entered = await releaser.SemaphoreSlim.WaitAsync(timeout, cancellationToken).ConfigureAwait(configureAwaitOptions);
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        if (!entered)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return false;
        }

        try
        {
            if (task is not null)
            {
                await task().ConfigureAwait(configureAwaitOptions);
            }
        }
        finally
        {
            _dictionary.Release(releaser);
        }

        return true;
    }
#pragma warning restore CA1068 // CancellationToken parameters must come last
#endif
    #endregion AsynchronousTryNet8.0

    #region Asynchronous

    /// <summary>
    /// Asynchronously lock based on a key.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>A disposable value.</returns>
    public ValueTask<IDisposable> LockAsync(TKey key, bool continueOnCapturedContext = false)
    {
        // Keep user-defined comparisons inside an async method to isolate changes to the caller's execution context.
        if (!_dictionary.CanCompareDirectly)
        {
            return LockAsync(key, CancellationToken.None, continueOnCapturedContext);
        }

        try
        {
            var releaser = GetOrAdd(key);
            return LockAsyncHelper.Complete<IDisposable>(releaser.SemaphoreSlim.WaitAsync(), releaser, continueOnCapturedContext);
        }
        catch (Exception exception)
        {
            return LockAsyncHelper.FromException<IDisposable>(exception);
        }
    }

    /// <summary>
    /// Asynchronously lock based on a key, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>A disposable value.</returns>
    public async ValueTask<IDisposable> LockAsync(TKey key, CancellationToken cancellationToken, bool continueOnCapturedContext = false)
    {
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<IDisposable>(cancellationToken).ConfigureAwait(continueOnCapturedContext);
        }

        try
        {
            await releaser.SemaphoreSlim.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext);
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        return releaser;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>A disposable value of type <see cref="AsyncKeyedLockTimeoutReleaser{TKey}"/>.</returns>
    [Obsolete("Use LockOrNullAsync method instead as it is more performant.")]
    public async ValueTask<AsyncKeyedLockTimeoutReleaser<TKey>> LockAsync(TKey key, int millisecondsTimeout, bool continueOnCapturedContext = false)
    {
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = GetOrAdd(key);
        return new AsyncKeyedLockTimeoutReleaser<TKey>(await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout).ConfigureAwait(continueOnCapturedContext), releaser);
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="TimeSpan"/> to wait.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>A disposable value of type <see cref="AsyncKeyedLockTimeoutReleaser{TKey}"/>.</returns>
    [Obsolete("Use LockOrNullAsync method instead as it is more performant.")]
    public async ValueTask<AsyncKeyedLockTimeoutReleaser<TKey>> LockAsync(TKey key, TimeSpan timeout, bool continueOnCapturedContext = false)
    {
        TimeoutValidation.Validate(timeout);
        var releaser = GetOrAdd(key);
        return new AsyncKeyedLockTimeoutReleaser<TKey>(await releaser.SemaphoreSlim.WaitAsync(timeout).ConfigureAwait(continueOnCapturedContext), releaser);
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>A disposable value of type <see cref="AsyncKeyedLockTimeoutReleaser{TKey}"/>.</returns>
    [Obsolete("Use LockOrNullAsync method instead as it is more performant.")]
    public async ValueTask<AsyncKeyedLockTimeoutReleaser<TKey>> LockAsync(TKey key, int millisecondsTimeout, CancellationToken cancellationToken, bool continueOnCapturedContext = false)
    {
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<AsyncKeyedLockTimeoutReleaser<TKey>>(cancellationToken).ConfigureAwait(continueOnCapturedContext);
        }

        try
        {
            return new AsyncKeyedLockTimeoutReleaser<TKey>(await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout, cancellationToken).ConfigureAwait(continueOnCapturedContext), releaser);
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>A disposable value of type <see cref="AsyncKeyedLockTimeoutReleaser{TKey}"/>.</returns>
    [Obsolete("Use LockOrNullAsync method instead as it is more performant.")]
    public async ValueTask<AsyncKeyedLockTimeoutReleaser<TKey>> LockAsync(TKey key, TimeSpan timeout, CancellationToken cancellationToken, bool continueOnCapturedContext = false)
    {
        TimeoutValidation.Validate(timeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<AsyncKeyedLockTimeoutReleaser<TKey>>(cancellationToken).ConfigureAwait(continueOnCapturedContext);
        }

        try
        {
            return new AsyncKeyedLockTimeoutReleaser<TKey>(await releaser.SemaphoreSlim.WaitAsync(timeout, cancellationToken).ConfigureAwait(continueOnCapturedContext), releaser);
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> LockOrNullAsync(TKey key, int millisecondsTimeout, bool continueOnCapturedContext = false)
    {
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = GetOrAdd(key);
        if (await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout).ConfigureAwait(continueOnCapturedContext))
        {
            return releaser;
        }

        _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
        return null;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="TimeSpan"/> to wait.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> LockOrNullAsync(TKey key, TimeSpan timeout, bool continueOnCapturedContext = false)
    {
        TimeoutValidation.Validate(timeout);
        var releaser = GetOrAdd(key);
        if (await releaser.SemaphoreSlim.WaitAsync(timeout).ConfigureAwait(continueOnCapturedContext))
        {
            return releaser;
        }

        _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
        return null;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> LockOrNullAsync(TKey key, int millisecondsTimeout, CancellationToken cancellationToken, bool continueOnCapturedContext = false)
    {
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<IDisposable?>(cancellationToken).ConfigureAwait(continueOnCapturedContext);
        }

        try
        {
            if (await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout, cancellationToken).ConfigureAwait(continueOnCapturedContext))
            {
                return releaser;
            }
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
        return null;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> LockOrNullAsync(TKey key, TimeSpan timeout, CancellationToken cancellationToken, bool continueOnCapturedContext = false)
    {
        TimeoutValidation.Validate(timeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<IDisposable?>(cancellationToken).ConfigureAwait(continueOnCapturedContext);
        }

        try
        {
            if (await releaser.SemaphoreSlim.WaitAsync(timeout, cancellationToken).ConfigureAwait(continueOnCapturedContext))
            {
                return releaser;
            }
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
        return null;
    }
    #endregion Asynchronous

    #region AsynchronousNet8.0
#if NET8_0_OR_GREATER
#pragma warning disable CA1068 // CancellationToken parameters must come last
    /// <summary>
    /// Asynchronously lock based on a key.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>A disposable value.</returns>
    public async ValueTask<IDisposable> LockAsync(TKey key, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        var releaser = GetOrAdd(key);
        await releaser.SemaphoreSlim.WaitAsync().ConfigureAwait(configureAwaitOptions);
        return releaser;
    }

    /// <summary>
    /// Asynchronously lock based on a key, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>A disposable value.</returns>
    public async ValueTask<IDisposable> LockAsync(TKey key, CancellationToken cancellationToken, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<IDisposable>(cancellationToken).ConfigureAwait(configureAwaitOptions);
        }

        try
        {
            await releaser.SemaphoreSlim.WaitAsync(cancellationToken).ConfigureAwait(configureAwaitOptions);
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        return releaser;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>A disposable value of type <see cref="AsyncKeyedLockTimeoutReleaser{TKey}"/>.</returns>
    [Obsolete("Use LockOrNullAsync method instead as it is more performant.")]
    public async ValueTask<AsyncKeyedLockTimeoutReleaser<TKey>> LockAsync(TKey key, int millisecondsTimeout, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = GetOrAdd(key);
        return new AsyncKeyedLockTimeoutReleaser<TKey>(await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout).ConfigureAwait(configureAwaitOptions), releaser);
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="TimeSpan"/> to wait.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>A disposable value of type <see cref="AsyncKeyedLockTimeoutReleaser{TKey}"/>.</returns>
    [Obsolete("Use LockOrNullAsync method instead as it is more performant.")]
    public async ValueTask<AsyncKeyedLockTimeoutReleaser<TKey>> LockAsync(TKey key, TimeSpan timeout, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        TimeoutValidation.Validate(timeout);
        var releaser = GetOrAdd(key);
        return new AsyncKeyedLockTimeoutReleaser<TKey>(await releaser.SemaphoreSlim.WaitAsync(timeout).ConfigureAwait(configureAwaitOptions), releaser);
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>A disposable value of type <see cref="AsyncKeyedLockTimeoutReleaser{TKey}"/>.</returns>
    [Obsolete("Use LockOrNullAsync method instead as it is more performant.")]
    public async ValueTask<AsyncKeyedLockTimeoutReleaser<TKey>> LockAsync(TKey key, int millisecondsTimeout, CancellationToken cancellationToken, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<AsyncKeyedLockTimeoutReleaser<TKey>>(cancellationToken).ConfigureAwait(configureAwaitOptions);
        }

        try
        {
            return new AsyncKeyedLockTimeoutReleaser<TKey>(await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout, cancellationToken).ConfigureAwait(configureAwaitOptions), releaser);
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>A disposable value of type <see cref="AsyncKeyedLockTimeoutReleaser{TKey}"/>.</returns>
    [Obsolete("Use LockOrNullAsync method instead as it is more performant.")]
    public async ValueTask<AsyncKeyedLockTimeoutReleaser<TKey>> LockAsync(TKey key, TimeSpan timeout, CancellationToken cancellationToken, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        TimeoutValidation.Validate(timeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<AsyncKeyedLockTimeoutReleaser<TKey>>(cancellationToken).ConfigureAwait(configureAwaitOptions);
        }

        try
        {
            return new AsyncKeyedLockTimeoutReleaser<TKey>(await releaser.SemaphoreSlim.WaitAsync(timeout, cancellationToken).ConfigureAwait(configureAwaitOptions), releaser);
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> LockOrNullAsync(TKey key, int millisecondsTimeout, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = GetOrAdd(key);
        if (await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout).ConfigureAwait(configureAwaitOptions))
        {
            return releaser;
        }

        _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
        return null;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="TimeSpan"/> to wait.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> LockOrNullAsync(TKey key, TimeSpan timeout, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        TimeoutValidation.Validate(timeout);
        var releaser = GetOrAdd(key);
        if (await releaser.SemaphoreSlim.WaitAsync(timeout).ConfigureAwait(configureAwaitOptions))
        {
            return releaser;
        }

        _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
        return null;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> LockOrNullAsync(TKey key, int millisecondsTimeout, CancellationToken cancellationToken, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        TimeoutValidation.Validate(millisecondsTimeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<IDisposable?>(cancellationToken).ConfigureAwait(configureAwaitOptions);
        }

        try
        {
            if (await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout, cancellationToken).ConfigureAwait(configureAwaitOptions))
            {
                return releaser;
            }
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
        return null;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, while observing a <see cref="CancellationToken"/>.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> LockOrNullAsync(TKey key, TimeSpan timeout, CancellationToken cancellationToken, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        TimeoutValidation.Validate(timeout);
        var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
        if (releaser is null)
        {
            return await Task.FromCanceled<IDisposable?>(cancellationToken).ConfigureAwait(configureAwaitOptions);
        }

        try
        {
            if (await releaser.SemaphoreSlim.WaitAsync(timeout, cancellationToken).ConfigureAwait(configureAwaitOptions))
            {
                return releaser;
            }
        }
        catch (OperationCanceledException)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            throw;
        }

        _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
        return null;
    }
#pragma warning restore CA1068 // CancellationToken parameters must come last
#endif
    #endregion AsynchronousNet8.0

    #region ConditionalSynchronous

    /// <summary>
    /// Synchronously lock based on a key. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public IDisposable? ConditionalLock(TKey key, bool getLock)
    {
        if (getLock)
        {
            return Lock(key);
        }

        return null;
    }

    /// <summary>
    /// Synchronously lock based on a key, while observing a <see cref="CancellationToken"/>. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public IDisposable? ConditionalLock(TKey key, bool getLock, CancellationToken cancellationToken)
    {
        if (getLock)
        {
            return Lock(key, cancellationToken);
        }

        return null;
    }

    /// <summary>
    /// Synchronously lock based on a key, setting a limit for the <see cref="TimeSpan"/> to wait. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public IDisposable? ConditionalLock(TKey key, bool getLock, int millisecondsTimeout)
    {
        if (getLock)
        {
            return LockOrNull(key, millisecondsTimeout);
        }

        return null;
    }

    /// <summary>
    /// Synchronously lock based on a key, setting a limit for the <see cref="TimeSpan"/> to wait. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public IDisposable? ConditionalLock(TKey key, bool getLock, TimeSpan timeout)
    {
        if (getLock)
        {
            return LockOrNull(key, timeout);
        }

        return null;
    }

    /// <summary>
    /// Synchronously lock based on a key, setting a limit for the number of milliseconds to wait, while observing a <see cref="CancellationToken"/>. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public IDisposable? ConditionalLock(TKey key, bool getLock, int millisecondsTimeout, CancellationToken cancellationToken)
    {
        if (getLock)
        {
            return LockOrNull(key, millisecondsTimeout, cancellationToken);
        }

        return null;
    }

    /// <summary>
    /// Synchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, while observing a <see cref="CancellationToken"/>. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public IDisposable? ConditionalLock(TKey key, bool getLock, TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (getLock)
        {
            return LockOrNull(key, timeout, cancellationToken);
        }

        return null;
    }
    #endregion ConditionalSynchronous

    #region ConditionalAsynchronous

    /// <summary>
    /// Asynchronously lock based on a key. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> ConditionalLockAsync(TKey key, bool getLock, bool continueOnCapturedContext = false)
    {
        if (getLock)
        {
            return await LockAsync(key, continueOnCapturedContext).ConfigureAwait(continueOnCapturedContext);
        }

        return null;
    }

    /// <summary>
    /// Asynchronously lock based on a key, while observing a <see cref="CancellationToken"/>. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> ConditionalLockAsync(TKey key, bool getLock, CancellationToken cancellationToken, bool continueOnCapturedContext = false)
    {
        if (getLock)
        {
            return await LockAsync(key, cancellationToken, continueOnCapturedContext).ConfigureAwait(continueOnCapturedContext);
        }

        return null;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> ConditionalLockAsync(TKey key, bool getLock, int millisecondsTimeout, bool continueOnCapturedContext = false)
    {
        if (getLock)
        {
            return await LockOrNullAsync(key, millisecondsTimeout, continueOnCapturedContext).ConfigureAwait(continueOnCapturedContext);
        }

        return null;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="TimeSpan"/> to wait. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> ConditionalLockAsync(TKey key, bool getLock, TimeSpan timeout, bool continueOnCapturedContext = false)
    {
        if (getLock)
        {
            return await LockOrNullAsync(key, timeout, continueOnCapturedContext).ConfigureAwait(continueOnCapturedContext);
        }

        return null;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait, while observing a <see cref="CancellationToken"/>. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> ConditionalLockAsync(TKey key, bool getLock, int millisecondsTimeout, CancellationToken cancellationToken, bool continueOnCapturedContext = false)
    {
        if (getLock)
        {
            return await LockOrNullAsync(key, millisecondsTimeout, cancellationToken, continueOnCapturedContext).ConfigureAwait(continueOnCapturedContext);
        }

        return null;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, while observing a <see cref="CancellationToken"/>. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="continueOnCapturedContext">true to attempt to marshal the continuation back to the original context captured; otherwise, false. Defaults to false.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> ConditionalLockAsync(TKey key, bool getLock, TimeSpan timeout, CancellationToken cancellationToken, bool continueOnCapturedContext = false)
    {
        if (getLock)
        {
            return await LockOrNullAsync(key, timeout, cancellationToken, continueOnCapturedContext).ConfigureAwait(continueOnCapturedContext);
        }

        return null;
    }
    #endregion ConditionalAsynchronous

    #region ConditionalAsynchronousNet8.0
#if NET8_0_OR_GREATER
#pragma warning disable CA1068 // CancellationToken parameters must come last
    /// <summary>
    /// Asynchronously lock based on a key. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> ConditionalLockAsync(TKey key, bool getLock, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        if (getLock)
        {
            var releaser = GetOrAdd(key);
            await releaser.SemaphoreSlim.WaitAsync().ConfigureAwait(configureAwaitOptions);
            return releaser;
        }

        return null;
    }

    /// <summary>
    /// Asynchronously lock based on a key, while observing a <see cref="CancellationToken"/>. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> ConditionalLockAsync(TKey key, bool getLock, CancellationToken cancellationToken, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        if (getLock)
        {
            var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
            if (releaser is null)
            {
                return await Task.FromCanceled<IDisposable?>(cancellationToken).ConfigureAwait(configureAwaitOptions);
            }

            try
            {
                await releaser.SemaphoreSlim.WaitAsync(cancellationToken).ConfigureAwait(configureAwaitOptions);
            }
            catch (OperationCanceledException)
            {
                _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
                throw;
            }

            return releaser;
        }

        return null;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> ConditionalLockAsync(TKey key, bool getLock, int millisecondsTimeout, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        if (getLock)
        {
            TimeoutValidation.Validate(millisecondsTimeout);
            var releaser = GetOrAdd(key);
            if (await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout).ConfigureAwait(configureAwaitOptions))
            {
                return releaser;
            }

            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return null;
        }

        return null;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="TimeSpan"/> to wait. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> ConditionalLockAsync(TKey key, bool getLock, TimeSpan timeout, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        if (getLock)
        {
            TimeoutValidation.Validate(timeout);
            var releaser = GetOrAdd(key);
            if (await releaser.SemaphoreSlim.WaitAsync(timeout).ConfigureAwait(configureAwaitOptions))
            {
                return releaser;
            }

            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
            return null;
        }

        return null;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the number of milliseconds to wait, while observing a <see cref="CancellationToken"/>. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <param name="millisecondsTimeout">The number of milliseconds to wait, <see cref="Timeout.Infinite"/> (-1) to wait indefinitely, or zero to test the state of the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> ConditionalLockAsync(TKey key, bool getLock, int millisecondsTimeout, CancellationToken cancellationToken, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        if (getLock)
        {
            TimeoutValidation.Validate(millisecondsTimeout);
            var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
            if (releaser is null)
            {
                return await Task.FromCanceled<IDisposable?>(cancellationToken).ConfigureAwait(configureAwaitOptions);
            }

            try
            {
                if (await releaser.SemaphoreSlim.WaitAsync(millisecondsTimeout, cancellationToken).ConfigureAwait(configureAwaitOptions))
                {
                    return releaser;
                }
            }
            catch (OperationCanceledException)
            {
                _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
                throw;
            }

            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
        }

        return null;
    }

    /// <summary>
    /// Asynchronously lock based on a key, setting a limit for the <see cref="System.TimeSpan"/> to wait, while observing a <see cref="CancellationToken"/>. If the condition is false, it enters without locking.
    /// </summary>
    /// <param name="key">The key to lock on.</param>
    /// <param name="getLock">Condition for getting lock if true, otherwise enters without locking.</param>
    /// <param name="timeout">A <see cref="TimeSpan"/> that represents the number of milliseconds to wait, a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely, or a <see cref="TimeSpan"/> that represents 0 milliseconds to test the wait handle and return immediately.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> to observe.</param>
    /// <param name="configureAwaitOptions">Await options. Only <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/> and <see cref="ConfigureAwaitOptions.ForceYielding"/> may be set.</param>
    /// <returns>A disposable value if entered, otherwise null.</returns>
    public async ValueTask<IDisposable?> ConditionalLockAsync(TKey key, bool getLock, TimeSpan timeout, CancellationToken cancellationToken, ConfigureAwaitOptions configureAwaitOptions)
    {
        ConfigureAwaitOptionsHelper.Validate(configureAwaitOptions);
        if (getLock)
        {
            TimeoutValidation.Validate(timeout);
            var releaser = _dictionary.GetOrAddCancellable(key, cancellationToken);
            if (releaser is null)
            {
                return await Task.FromCanceled<IDisposable?>(cancellationToken).ConfigureAwait(configureAwaitOptions);
            }

            try
            {
                if (await releaser.SemaphoreSlim.WaitAsync(timeout, cancellationToken).ConfigureAwait(configureAwaitOptions))
                {
                    return releaser;
                }
            }
            catch (OperationCanceledException)
            {
                _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
                throw;
            }

            _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
        }

        return null;
    }
#pragma warning restore CA1068 // CancellationToken parameters must come last
#endif
    #endregion ConditionalAsynchronousNet8.0

    /// <summary>
    /// Checks whether any permits are in use for the given key.
    /// </summary>
    /// <param name="key">The key requests are locked on.</param>
    /// <returns><see langword="true"/> if the key is in use; otherwise, false.</returns>
    public bool IsInUse(TKey key) => GetCurrentCount(key) < MaxCount;

    /// <summary>
    /// Get the number of requests concurrently locked for a given key.
    /// </summary>
    /// <param name="key">The key requests are locked on.</param>
    /// <returns>The number of requests.</returns>
    [Obsolete("This method should not longer be used as it is confusing with Semaphore terminology. Use <see cref=\"GetCurrentCount\"/> or <see cref=\"GetRemaningCount\"/> instead depending what you want to do.", true)]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetCount(TKey key) => GetRemainingCount(key);

    /// <summary>
    /// Gets the number of permits in use for a given key, excluding queued requests.
    /// </summary>
    /// <param name="key">The key requests are locked on.</param>
    /// <returns>A snapshot of the number of permits in use.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetRemainingCount(TKey key) => MaxCount - GetCurrentCount(key);

    /// <summary>
    /// Gets the number of permits available for a given key.
    /// </summary>
    /// <param name="key">The key requests are locked on.</param>
    /// <returns>A snapshot of the number of permits available.</returns>
    public int GetCurrentCount(TKey key)
    {
        if (!_dictionary.TryGetValue(key, out var releaser))
        {
            return MaxCount;
        }

        if (!_dictionary.PoolingEnabled)
        {
            return releaser.SemaphoreSlim.CurrentCount;
        }

        if (!releaser.TryIncrement(key))
        {
            return MaxCount;
        }

        int count = releaser.SemaphoreSlim.CurrentCount;
        _dictionary.ReleaseWithoutSemaphoreRelease(releaser);
        return count;
    }

    /// <summary>
    /// Disposes the AsyncKeyedLocker.
    /// </summary>
    /// <remarks>Stop new acquisitions and finish all pending waits and releases before disposing.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => Dispose(true);

    /// <summary>
    /// Disposes the AsyncKeyedLocker.
    /// </summary>
    /// <param name="disposing">True to dispose managed resources, or false to skip cleanup.</param>
    /// <remarks>Stop new acquisitions and finish all pending waits and releases before disposing.</remarks>
    public void Dispose(bool disposing)
    {
        if (disposing && Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _dictionary.Dispose();
        }
    }
}
