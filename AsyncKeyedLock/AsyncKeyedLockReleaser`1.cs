// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AsyncKeyedLock;

/// <summary>
/// Represents an <see cref="IDisposable"/> for AsyncKeyedLock.
/// </summary>
/// <typeparam name="TKey">The type of key used to identify a lock.</typeparam>
#if NET5_0_OR_GREATER
[SkipLocalsInit]
#endif
public sealed class AsyncKeyedLockReleaser<TKey> : IDisposable
    where TKey : notnull
{
    private readonly SemaphoreSlim _semaphoreSlim;
    private readonly AsyncKeyedLockDictionary<TKey> _dictionary;
    private TKey _key;
    private int _referenceCount;

    internal AsyncKeyedLockReleaser(TKey key, SemaphoreSlim semaphoreSlim, AsyncKeyedLockDictionary<TKey> dictionary, int initialReferenceCount)
    {
        _key = key;
        _semaphoreSlim = semaphoreSlim;
        _dictionary = dictionary;
        _referenceCount = initialReferenceCount;
    }

    /// <summary>
    /// Gets the key used for locking.
    /// </summary>
    public TKey Key
    {
        get => _key;
        internal set => _key = value;
    }

    /// <summary>
    /// Gets the current reference count for the specific <see cref="Key"/>.
    /// This includes holders, pending acquisition requests and temporary
    /// references used internally to prevent premature recycling.
    /// </summary>
    /// <remarks>
    /// Use <see cref="AsyncKeyedLocker{TKey}.GetRemainingCount(TKey)"/>
    /// to obtain the number of permits currently in use.
    /// </remarks>
    public int ReferenceCount => Volatile.Read(ref _referenceCount);

    /// <summary>
    /// Gets the exposed <see cref="SemaphoreSlim"/> instance used to limit the number of threads that can access the lock concurrently.
    /// </summary>
    public SemaphoreSlim SemaphoreSlim => _semaphoreSlim;

    // A rented object stays at zero until it wins insertion. A stale lookup
    // must never be able to acquire a candidate that might lose that race.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Activate() => Volatile.Write(ref _referenceCount, 1);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool DropReference() => Interlocked.Decrement(ref _referenceCount) == 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryAddReference()
    {
        int count = Volatile.Read(ref _referenceCount);
        while (count > 0)
        {
            if (count == int.MaxValue)
            {
                throw new InvalidOperationException("The maximum number of lock references has been reached.");
            }

            int previous = Interlocked.CompareExchange(ref _referenceCount, count + 1, count);
            if (previous == count)
            {
                return true;
            }

            count = previous;
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryIncrement(TKey key)
    {
        if (!TryAddReference())
        {
            return false;
        }

        // Pin the binding before reading its key. It may have been recycled
        // between the dictionary lookup and the successful increment.
        return (!typeof(TKey).IsValueType && ReferenceEquals(_key, key)) || ComparePinnedKey(key);
    }

    private bool ComparePinnedKey(TKey key)
    {
        if (!_dictionary.CanCompareDirectly)
        {
            return CompleteIncrement(key);
        }

        // Only ordinal strings and built-in value types reach this path.
        bool matches = typeof(TKey).IsValueType
            ? EqualityComparer<TKey>.Default.Equals(_key, key)
            : string.Equals((string)(object)_key, (string)(object)key, StringComparison.Ordinal);
        if (!matches)
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(this);
        }

        return matches;
    }

    private bool CompleteIncrement(TKey key)
    {
        bool keysEqual = false;
        try
        {
            keysEqual = _dictionary.KeysEqual(_key, key);
            return keysEqual;
        }
        finally
        {
            if (!keysEqual)
            {
                _dictionary.ReleaseWithoutSemaphoreRelease(this);
            }
        }
    }

    /// <summary>
    /// Releases the <see cref="SemaphoreSlim"/> object once.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose()
    {
        _dictionary.Release(this);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Dispose(bool enteredSemaphore)
    {
        if (enteredSemaphore)
        {
            _dictionary.Release(this);
        }
        else
        {
            _dictionary.ReleaseWithoutSemaphoreRelease(this);
        }
    }
}
