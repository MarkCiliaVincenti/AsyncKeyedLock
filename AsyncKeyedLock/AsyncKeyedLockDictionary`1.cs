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
    internal readonly IEqualityComparer<TKey> _keyComparer;
    internal readonly bool _compareOutsideLock;
#pragma warning restore SA1401 // Fields should be private

    public AsyncKeyedLockDictionary(AsyncKeyedLockOptions options)
    {
        if (options.MaxCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.MaxCount, $"{nameof(options.MaxCount)} should be greater than or equal to 1.");
        }

        _keyComparer = GetKeyComparer(null, out _compareOutsideLock);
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

        _keyComparer = GetKeyComparer(comparer, out _compareOutsideLock);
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

        _keyComparer = GetKeyComparer(null, out _compareOutsideLock);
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

        _keyComparer = GetKeyComparer(comparer, out _compareOutsideLock);
        MaxCount = options.MaxCount;
        if (options.PoolSize <= 0)
        {
            return;
        }

        PoolingEnabled = true;
        _pool = new AsyncKeyedLockPool<TKey>(this, options.PoolSize, options.PoolInitialFill);
    }

    public int MaxCount { get; private set; }
    public bool PoolingEnabled { get; internal set; }

    private static IEqualityComparer<TKey> GetKeyComparer(IEqualityComparer<TKey>? comparer, out bool compareOutsideLock)
    {
        bool usesDefault = comparer is null || ReferenceEquals(comparer, EqualityComparer<TKey>.Default);
        // Even a default comparer can call user code through a key's equality implementation.
        compareOutsideLock = typeof(TKey) == typeof(string)
            ? !usesDefault && !ReferenceEquals(comparer, StringComparer.Ordinal) &&
                !ReferenceEquals(comparer, StringComparer.OrdinalIgnoreCase)
            : !usesDefault || !(typeof(TKey).IsPrimitive || typeof(TKey).IsEnum);

        return comparer ?? EqualityComparer<TKey>.Default;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool KeysEqual(TKey x, TKey y) => _keyComparer.Equals(x, y);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public AsyncKeyedLockReleaser<TKey> GetOrAdd(TKey key)
    {
        if (PoolingEnabled)
        {
            if (TryGetValue(key, out var releaser) && releaser.TryIncrement(key))
            {
                return releaser;
            }

            var releaserToAdd = _pool!.GetObject(key);
            if (TryAdd(key, releaserToAdd))
            {
                releaserToAdd.IsNotInUse = false;
                return releaserToAdd;
            }

            while (true)
            {
                releaser = GetOrAdd(key, releaserToAdd);
                if (ReferenceEquals(releaser, releaserToAdd))
                {
                    releaserToAdd.IsNotInUse = false;
                    return releaser;
                }

                if (releaser.TryIncrement(key))
                {
                    releaserToAdd.IsNotInUse = true;
                    _pool.PutObject(releaserToAdd);
                    return releaser;
                }
            }
        }

        if (TryGetValue(key, out var releaserNoPooling) && releaserNoPooling.TryIncrementNoPooling())
        {
            return releaserNoPooling;
        }

        var releaserToAddNoPooling = new AsyncKeyedLockReleaser<TKey>(key, new SemaphoreSlim(MaxCount, MaxCount), this);
        if (TryAdd(key, releaserToAddNoPooling))
        {
            return releaserToAddNoPooling;
        }

        while (true)
        {
            releaserNoPooling = GetOrAdd(key, releaserToAddNoPooling);
            if (ReferenceEquals(releaserNoPooling, releaserToAddNoPooling) || releaserNoPooling.TryIncrementNoPooling())
            {
                return releaserNoPooling;
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Release(AsyncKeyedLockReleaser<TKey> releaser)
    {
        if (PoolingEnabled)
        {
#if NET9_0_OR_GREATER
            releaser.Lock!.Enter();
#else
            Monitor.Enter(releaser);
#endif

            if (releaser.ReferenceCount == 1)
            {
                TryRemove(releaser.Key, out _);
                releaser.IsNotInUse = true;
#if NET9_0_OR_GREATER
                releaser.Lock.Exit();
#else
                Monitor.Exit(releaser);
#endif
                _pool!.PutObject(releaser);
                releaser.SemaphoreSlim.Release();
                return;
            }

            --releaser.ReferenceCount;
#if NET9_0_OR_GREATER
            releaser.Lock.Exit();
#else
            Monitor.Exit(releaser);
#endif
        }
        else
        {
            Monitor.Enter(releaser);

            if (releaser.ReferenceCount == 1)
            {
                TryRemove(releaser.Key, out _);
                releaser.IsNotInUse = true;
                Monitor.Exit(releaser);
                releaser.SemaphoreSlim.Release();
                return;
            }

            --releaser.ReferenceCount;
            Monitor.Exit(releaser);
        }

        releaser.SemaphoreSlim.Release();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ReleaseWithoutSemaphoreRelease(AsyncKeyedLockReleaser<TKey> releaser)
    {
        if (PoolingEnabled)
        {
#if NET9_0_OR_GREATER
            releaser.Lock!.Enter();
#else
            Monitor.Enter(releaser);
#endif

            if (releaser.ReferenceCount == 1)
            {
                releaser.IsNotInUse = true;
#if NET9_0_OR_GREATER
                releaser.Lock.Exit();
#else
                Monitor.Exit(releaser);
#endif
                // Removing the entry can call user code through its comparer.
                TryRemove(releaser.Key, out _);
                _pool!.PutObject(releaser);
                return;
            }

            --releaser.ReferenceCount;
#if NET9_0_OR_GREATER
            releaser.Lock.Exit();
#else
            Monitor.Exit(releaser);
#endif
        }
        else
        {
            Monitor.Enter(releaser);

            if (releaser.ReferenceCount == 1)
            {
                TryRemove(releaser.Key, out _);
                releaser.IsNotInUse = true;
                Monitor.Exit(releaser);
                return;
            }

            --releaser.ReferenceCount;
            Monitor.Exit(releaser);
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Best effort")]
    public void Dispose()
    {
        foreach (var semaphore in Values)
        {
            try
            {
                semaphore?.Dispose();
            }
            catch { } // do nothing
        }

        Clear();
        if (PoolingEnabled)
        {
            try
            {
                _pool!.Dispose();
            }
            catch { } // do nothing
        }
    }
}
