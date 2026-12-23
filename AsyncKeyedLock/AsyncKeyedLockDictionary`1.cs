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
    private readonly IEqualityComparer<TKey> _keyComparer;

    public AsyncKeyedLockDictionary(AsyncKeyedLockOptions options)
    {
        if (options.MaxCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.MaxCount, $"{nameof(options.MaxCount)} should be greater than or equal to 1.");
        }

        _keyComparer = EqualityComparer<TKey>.Default;
        CanCompareDirectly = IsKnownComparer(_keyComparer);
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

        _keyComparer = comparer ?? EqualityComparer<TKey>.Default;
        CanCompareDirectly = IsKnownComparer(_keyComparer);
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

        _keyComparer = EqualityComparer<TKey>.Default;
        CanCompareDirectly = IsKnownComparer(_keyComparer);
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

        _keyComparer = comparer ?? EqualityComparer<TKey>.Default;
        CanCompareDirectly = IsKnownComparer(_keyComparer);
        MaxCount = options.MaxCount;
        if (options.PoolSize <= 0)
        {
            return;
        }

        _pool = new AsyncKeyedLockPool<TKey>(this, options.PoolSize, options.PoolInitialFill);
    }

    public int MaxCount { get; private set; }
    public bool PoolingEnabled => _pool is not null;

    internal bool CanCompareDirectly { get; }

    internal static bool IsKnownComparer(IEqualityComparer<TKey> comparer)
    {
        if (typeof(TKey) == typeof(string))
        {
            return ReferenceEquals(comparer, EqualityComparer<TKey>.Default) ||
                ReferenceEquals(comparer, StringComparer.Ordinal);
        }

        // Even a default comparer can invoke user code for other types.
        return (typeof(TKey).IsPrimitive || typeof(TKey).IsEnum || typeof(TKey) == typeof(Guid)) &&
            ReferenceEquals(comparer, EqualityComparer<TKey>.Default);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool KeysEqual(TKey x, TKey y) => _keyComparer.Equals(x, y);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public AsyncKeyedLockReleaser<TKey> GetOrAdd(TKey key)
    {
        if (PoolingEnabled)
        {
            if (TryGetValue(key, out var existing) && existing.TryIncrement(key))
            {
                return existing;
            }

            var candidate = _pool!.GetObject(key);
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
            var entry = GetOrAdd(key, candidate);
            if (ReferenceEquals(entry, candidate))
            {
                candidate.Activate();
                return candidate;
            }

            if (entry.TryIncrement(key))
            {
                _pool!.PutObject(candidate);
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

    // Null means cancellation before acquiring a reference. The caller preserves
    // the cancellation behavior of its synchronous or asynchronous semaphore wait.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal AsyncKeyedLockReleaser<TKey>? GetOrAddCancellable(TKey key, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            if (key is null)
            {
                throw new ArgumentNullException(nameof(key));
            }

            return null;
        }

        return _pool is { } pool
            ? GetOrAddCancellablePooled(key, pool, cancellationToken)
            : GetOrAddCancellableUnpooled(key, cancellationToken);
    }

    private AsyncKeyedLockReleaser<TKey>? GetOrAddCancellablePooled(TKey key, AsyncKeyedLockPool<TKey> pool, CancellationToken cancellationToken)
    {
        if (TryGetValue(key, out var existing) && existing.TryIncrement(key))
        {
            return existing;
        }

        var candidate = pool.GetObject(key);
        if (TryAdd(key, candidate))
        {
            candidate.Activate();
            return candidate;
        }

        SpinWait spinner = default;
        while (!cancellationToken.IsCancellationRequested)
        {
            var entry = GetOrAdd(key, candidate);
            if (ReferenceEquals(entry, candidate))
            {
                candidate.Activate();
                return candidate;
            }

            if (entry.TryIncrement(key))
            {
                pool.PutObject(candidate);
                return entry;
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                spinner.SpinOnce();
            }
        }

        // Only an unpublished candidate can be returned directly to the pool.
        pool.PutObject(candidate);
        return null;
    }

    private AsyncKeyedLockReleaser<TKey>? GetOrAddCancellableUnpooled(TKey key, CancellationToken cancellationToken)
    {
        if (TryGetValue(key, out var existing) && existing.TryAddReference())
        {
            return existing;
        }

        var candidate = new AsyncKeyedLockReleaser<TKey>(key, new SemaphoreSlim(MaxCount, MaxCount), this, initialReferenceCount: 1);
        if (TryAdd(key, candidate))
        {
            return candidate;
        }

        SpinWait spinner = default;
        while (!cancellationToken.IsCancellationRequested)
        {
            var entry = GetOrAdd(key, candidate);
            if (ReferenceEquals(entry, candidate) || entry.TryAddReference())
            {
                return entry;
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                spinner.SpinOnce();
            }
        }

        return null;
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
