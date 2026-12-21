// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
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
    // The high word identifies the binding and the low word counts references.
    // Both must participate in the same compare-exchange to reject stale lookups.
    private long _state;

    internal AsyncKeyedLockReleaser(TKey key, SemaphoreSlim semaphoreSlim, AsyncKeyedLockDictionary<TKey> dictionary)
    {
        _key = key;
        _semaphoreSlim = semaphoreSlim;
        _dictionary = dictionary;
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
    /// Gets the number of threads processing or waiting to process for the specific <see cref="Key"/>.
    /// </summary>
    public int ReferenceCount => (int)Volatile.Read(ref _state);

    /// <summary>
    /// Gets the exposed <see cref="SemaphoreSlim"/> instance used to limit the number of threads that can access the lock concurrently.
    /// </summary>
    public SemaphoreSlim SemaphoreSlim => _semaphoreSlim;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal AsyncKeyedLockEntry<TKey> CreateEntry()
    {
        // We exclusively own the candidate. A lookup from a previous use can
        // only attempt a CAS with an older generation, even before insertion.
        int generation = (int)(_state >> 32) + 1;
        Volatile.Write(ref _state, ((long)generation << 32) | 1);
        return new AsyncKeyedLockEntry<TKey>(this, generation);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool IsActive(int generation)
    {
        long state = Volatile.Read(ref _state);
        return (int)(state >> 32) == generation && (int)state != 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryAddReference(int generation)
    {
        long state = Volatile.Read(ref _state);
        while ((int)(state >> 32) == generation && (int)state != 0)
        {
            if ((int)state == int.MaxValue)
            {
                throw new InvalidOperationException("The maximum number of lock references has been reached.");
            }

            long previous = Interlocked.CompareExchange(ref _state, state + 1, state);
            if (previous == state)
            {
                return true;
            }

            state = previous;
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal long DropReference() => Interlocked.Decrement(ref _state);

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
