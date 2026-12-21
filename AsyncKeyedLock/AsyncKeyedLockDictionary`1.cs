// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AsyncKeyedLock;

internal sealed class AsyncKeyedLockDictionary<TKey> :
    ConcurrentDictionary<TKey, AsyncKeyedLockEntry<TKey>>,
    IReadOnlyDictionary<TKey, AsyncKeyedLockReleaser<TKey>>, IDisposable
    where TKey : notnull
{
#pragma warning disable SA1401 // Fields should be private
    internal readonly AsyncKeyedLockPool<TKey>? _pool;
#pragma warning restore SA1401 // Fields should be private

    public AsyncKeyedLockDictionary(AsyncKeyedLockOptions options)
    {
        if (options.MaxCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.MaxCount, $"{nameof(options.MaxCount)} should be greater than or equal to 1.");
        }

        MaxCount = options.MaxCount;
        if (options.PoolSize <= 0)
        {
            return;
        }

        _pool = new AsyncKeyedLockPool<TKey>(this, options.PoolSize, options.PoolInitialFill);
    }

    public AsyncKeyedLockDictionary(AsyncKeyedLockOptions options, IEqualityComparer<TKey> comparer) : base(comparer)
    {
        if (options.MaxCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.MaxCount, $"{nameof(options.MaxCount)} should be greater than or equal to 1.");
        }

        MaxCount = options.MaxCount;
        if (options.PoolSize <= 0)
        {
            return;
        }

        _pool = new AsyncKeyedLockPool<TKey>(this, options.PoolSize, options.PoolInitialFill);
    }

    public AsyncKeyedLockDictionary(AsyncKeyedLockOptions options, int concurrencyLevel, int capacity) : base(concurrencyLevel, capacity)
    {
        if (options.MaxCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.MaxCount, $"{nameof(options.MaxCount)} should be greater than or equal to 1.");
        }

        MaxCount = options.MaxCount;
        if (options.PoolSize <= 0)
        {
            return;
        }

        _pool = new AsyncKeyedLockPool<TKey>(this, options.PoolSize, options.PoolInitialFill);
    }

    public AsyncKeyedLockDictionary(AsyncKeyedLockOptions options, int concurrencyLevel, int capacity, IEqualityComparer<TKey> comparer) : base(concurrencyLevel, capacity, comparer)
    {
        if (options.MaxCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.MaxCount, $"{nameof(options.MaxCount)} should be greater than or equal to 1.");
        }

        MaxCount = options.MaxCount;
        if (options.PoolSize <= 0)
        {
            return;
        }

        _pool = new AsyncKeyedLockPool<TKey>(this, options.PoolSize, options.PoolInitialFill);
    }

    public int MaxCount { get; private set; }

    // Preserve the public Index view without allocating a wrapper per binding.
    IEnumerable<TKey> IReadOnlyDictionary<TKey, AsyncKeyedLockReleaser<TKey>>.Keys => Keys;

    IEnumerable<AsyncKeyedLockReleaser<TKey>> IReadOnlyDictionary<TKey, AsyncKeyedLockReleaser<TKey>>.Values
        => Values.Select(static entry => entry.Releaser);

    AsyncKeyedLockReleaser<TKey> IReadOnlyDictionary<TKey, AsyncKeyedLockReleaser<TKey>>.this[TKey key] => this[key].Releaser;

    bool IReadOnlyDictionary<TKey, AsyncKeyedLockReleaser<TKey>>.TryGetValue(TKey key, out AsyncKeyedLockReleaser<TKey> value)
    {
        bool found = TryGetValue(key, out var entry);
        value = entry.Releaser;
        return found;
    }

    IEnumerator<KeyValuePair<TKey, AsyncKeyedLockReleaser<TKey>>> IEnumerable<KeyValuePair<TKey, AsyncKeyedLockReleaser<TKey>>>.GetEnumerator()
    {
        foreach (var pair in this)
        {
            yield return new KeyValuePair<TKey, AsyncKeyedLockReleaser<TKey>>(pair.Key, pair.Value.Releaser);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<KeyValuePair<TKey, AsyncKeyedLockReleaser<TKey>>>)this).GetEnumerator();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public AsyncKeyedLockReleaser<TKey> GetOrAdd(TKey key)
    {
        if (TryGetValue(key, out var existing) && existing.TryAddReference())
        {
            return existing.Releaser;
        }

        var candidate = _pool is null
            ? new AsyncKeyedLockReleaser<TKey>(key, new SemaphoreSlim(MaxCount, MaxCount), this)
            : _pool.GetObject(key);
        var entry = candidate.CreateEntry();
        return TryAdd(key, entry) ? candidate : AddOrJoin(key, entry);
    }

    private AsyncKeyedLockReleaser<TKey> AddOrJoin(TKey key, AsyncKeyedLockEntry<TKey> candidate)
    {
        SpinWait spinner = default;
        while (true)
        {
            var entry = GetOrAdd(key, candidate);
            if (ReferenceEquals(entry.Releaser, candidate.Releaser))
            {
                return candidate.Releaser;
            }

            if (entry.TryAddReference())
            {
                // A losing candidate was never published, so it needs no removal.
                candidate.Releaser.DropReference();
                if (candidate.Generation != int.MaxValue)
                {
                    _pool?.PutObject(candidate.Releaser);
                }

                return entry.Releaser;
            }

            spinner.SpinOnce();
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Release(AsyncKeyedLockReleaser<TKey> releaser)
    {
        // Keep our reference until the permit is restored. Otherwise a cancelling waiter
        // could drop the last reference and return the releaser to the pool too early.
        releaser.SemaphoreSlim.Release();
        ReleaseWithoutSemaphoreRelease(releaser);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ReleaseWithoutSemaphoreRelease(AsyncKeyedLockReleaser<TKey> releaser)
    {
        long state = releaser.DropReference();
        if ((int)state == 0)
        {
            TryRemove(releaser.Key, out _);
            // Never wrap a generation. Even an arbitrarily delayed lookup
            // must not be able to acquire a later binding of this object.
            if ((int)(state >> 32) != int.MaxValue)
            {
                _pool?.PutObject(releaser);
            }
        }
    }

    public void Dispose()
    {
        Clear();
        _pool?.Dispose();
    }
}
