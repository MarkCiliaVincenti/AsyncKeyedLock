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
#if NET9_0_OR_GREATER
    private readonly Lock? _lock;
#endif
    private readonly SemaphoreSlim _semaphoreSlim;
    private readonly AsyncKeyedLockDictionary<TKey> _dictionary;
    private TKey _key;
    private int _referenceCount = 1;

    // Publishing a pooled releaser as in use also publishes its new key.
    private volatile bool _isNotInUse;

    internal AsyncKeyedLockReleaser(TKey key, SemaphoreSlim semaphoreSlim, AsyncKeyedLockDictionary<TKey> dictionary)
    {
        _key = key;
        _semaphoreSlim = semaphoreSlim;
        _dictionary = dictionary;
#if NET9_0_OR_GREATER
        if (dictionary.PoolingEnabled)
        {
            _lock = new();
        }
#endif
    }

#if NET9_0_OR_GREATER
    internal Lock? Lock
    {
        get => _lock;
    }
#endif

    internal bool IsNotInUse
    {
        get => _isNotInUse;
        set => _isNotInUse = value;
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
    public int ReferenceCount
    {
        get => _referenceCount;
        internal set => _referenceCount = value;
    }

    /// <summary>
    /// Gets the exposed <see cref="SemaphoreSlim"/> instance used to limit the number of threads that can access the lock concurrently.
    /// </summary>
    public SemaphoreSlim SemaphoreSlim => _semaphoreSlim;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryIncrement(TKey key)
    {
#if NET9_0_OR_GREATER
        var gate = _lock!;
        if (gate.TryEnter())
#else
        if (Monitor.TryEnter(this))
#endif
        {
            TKey currentKey;
            try
            {
                if (IsNotInUse)
                {
                    return false;
                }

                // The releaser may have been recycled after the dictionary lookup.
                currentKey = _key;
                if (!typeof(TKey).IsValueType && ReferenceEquals(currentKey, key))
                {
                    ++_referenceCount;
                    return true;
                }

                if (!_dictionary._compareOutsideLock)
                {
                    // Custom value-type comparers always run outside the lock.
                    bool keysEqual = typeof(TKey).IsValueType
                        ? EqualityComparer<TKey>.Default.Equals(currentKey, key)
                        : _dictionary._keyComparer.Equals(currentKey, key);
                    if (keysEqual)
                    {
                        ++_referenceCount;
                    }

                    return keysEqual;
                }

                // Keep this binding alive while the comparer runs outside the lock.
                ++_referenceCount;
            }
            finally
            {
#if NET9_0_OR_GREATER
                gate.Exit();
#else
                Monitor.Exit(this);
#endif
            }

            return CompleteIncrement(currentKey, key);
        }

        return false;
    }

    private bool CompleteIncrement(TKey currentKey, TKey key)
    {
        bool keysEqual = false;
        try
        {
            keysEqual = _dictionary.KeysEqual(currentKey, key);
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

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryIncrementNoPooling()
    {
        if (Monitor.TryEnter(this))
        {
            if (IsNotInUse) // rare race condition
            {
                Monitor.Exit(this);
                return false;
            }

            ++_referenceCount;
            Monitor.Exit(this);
            return true;
        }

        return false;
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
