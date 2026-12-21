// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AsyncKeyedLock;

internal sealed class AsyncKeyedLockDictionary<TKey> : ConcurrentDictionary<TKey, AsyncKeyedLockReleaser<TKey>>, IDisposable
    where TKey : notnull
{
#pragma warning disable SA1401 // Fields should be private
    internal readonly AsyncKeyedLockPool<TKey>? _pool;
#pragma warning restore SA1401 // Fields should be private
    private readonly IEqualityComparer<TKey>? _keyComparer;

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

        PoolingEnabled = true;
        _pool = new AsyncKeyedLockPool<TKey>(this, options.PoolSize, options.PoolInitialFill);
    }

    public AsyncKeyedLockDictionary(AsyncKeyedLockOptions options, IEqualityComparer<TKey> comparer) : base(comparer)
    {
        if (options.MaxCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.MaxCount, $"{nameof(options.MaxCount)} should be greater than or equal to 1.");
        }

        _keyComparer = comparer;
        MaxCount = options.MaxCount;
        if (options.PoolSize <= 0)
        {
            return;
        }

        PoolingEnabled = true;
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

        PoolingEnabled = true;
        _pool = new AsyncKeyedLockPool<TKey>(this, options.PoolSize, options.PoolInitialFill);
    }

    public AsyncKeyedLockDictionary(AsyncKeyedLockOptions options, int concurrencyLevel, int capacity, IEqualityComparer<TKey> comparer) : base(concurrencyLevel, capacity, comparer)
    {
        if (options.MaxCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.MaxCount, $"{nameof(options.MaxCount)} should be greater than or equal to 1.");
        }

        _keyComparer = comparer;
        MaxCount = options.MaxCount;
        if (options.PoolSize <= 0)
        {
            return;
        }

        PoolingEnabled = true;
        _pool = new AsyncKeyedLockPool<TKey>(this, options.PoolSize, options.PoolInitialFill);
    }

    public int MaxCount { get; private set; }
    public bool PoolingEnabled { get; }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool KeysEqual(TKey x, TKey y) => _keyComparer is null
        ? EqualityComparer<TKey>.Default.Equals(x, y)
        : _keyComparer.Equals(x, y);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public AsyncKeyedLockReleaser<TKey> GetOrAdd(TKey key)
    {
        // Sample before lookup. A version read from the returned object alone
        // would miss reuse that occurred inside the dictionary lookup.
        long version = _pool?.ReuseVersion ?? 0;
        if (TryGetValue(key, out var existing) && existing.TryAddReference() &&
            (_pool is null || _pool.UnchangedSince(version) || existing.ValidateKey(key)))
        {
            return existing;
        }

        var candidate = _pool is null
            ? new AsyncKeyedLockReleaser<TKey>(key, new SemaphoreSlim(MaxCount, MaxCount), this)
            : _pool.GetObject(key);
        if (TryAdd(key, candidate))
        {
            if (PoolingEnabled)
            {
                candidate.Activate();
            }

            return candidate;
        }

        return AddOrJoin(key, candidate);
    }

    private AsyncKeyedLockReleaser<TKey> AddOrJoin(TKey key, AsyncKeyedLockReleaser<TKey> candidate)
    {
        SpinWait spinner = default;
        while (true)
        {
            var entry = GetOrAdd(key, candidate);
            if (ReferenceEquals(entry, candidate))
            {
                if (PoolingEnabled)
                {
                    candidate.Activate();
                }

                return candidate;
            }

            if (PoolingEnabled ? entry.TryIncrement(key) : entry.TryAddReference())
            {
                _pool?.PutObject(candidate);
                return entry;
            }

            // The winning thread is publishing or removing the entry.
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
        if (releaser.DropReference())
        {
            // Only the thread that reached zero can remove and recycle this object.
            TryRemove(releaser.Key, out _);
            _pool?.PutObject(releaser);
        }
    }

    public void Dispose()
    {
        Clear();
        _pool?.Dispose();
    }
}
