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
    public bool PoolingEnabled => _pool is not null;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public AsyncKeyedLockReleaser<TKey> GetOrAdd(TKey key)
    {
        if (PoolingEnabled)
        {
            // Sample before lookup, including any calls to the user's comparer.
            long generation = _pool!.Generation;
            if (TryGetValue(key, out var existing) && existing.TryIncrement(generation))
            {
                return existing;
            }

            var candidate = _pool.GetObject(key);
            if (TryAdd(key, candidate))
            {
                candidate.Activate();
                return candidate;
            }

            return AddOrJoinPooled(key, candidate);
        }

        if (TryGetValue(key, out var unpooled) && unpooled.TryAddReference())
        {
            return unpooled;
        }

        var created = new AsyncKeyedLockReleaser<TKey>(key, new SemaphoreSlim(MaxCount, MaxCount), this, initialReferenceCount: 1);
        return TryAdd(key, created) ? created : AddOrJoinUnpooled(key, created);
    }

    private AsyncKeyedLockReleaser<TKey> AddOrJoinPooled(TKey key, AsyncKeyedLockReleaser<TKey> candidate)
    {
        SpinWait spinner = default;
        while (true)
        {
            long generation = _pool!.Generation;
            var entry = GetOrAdd(key, candidate);
            if (ReferenceEquals(entry, candidate))
            {
                candidate.Activate();
                return candidate;
            }

            if (entry.TryIncrement(generation))
            {
                _pool.PutObject(candidate);
                return entry;
            }

            // The winning thread is publishing or removing the entry.
            spinner.SpinOnce();
        }
    }

    private AsyncKeyedLockReleaser<TKey> AddOrJoinUnpooled(TKey key, AsyncKeyedLockReleaser<TKey> candidate)
    {
        SpinWait spinner = default;
        while (true)
        {
            var entry = GetOrAdd(key, candidate);
            if (ReferenceEquals(entry, candidate) || entry.TryAddReference())
            {
                return entry;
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
