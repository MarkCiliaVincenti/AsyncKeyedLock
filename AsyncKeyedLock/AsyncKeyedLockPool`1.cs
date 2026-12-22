// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AsyncKeyedLock;

internal sealed class AsyncKeyedLockPool<TKey> : IDisposable
    where TKey : notnull
{
#if NET9_0_OR_GREATER
    private readonly Lock _lock = new();
#endif
    private readonly AsyncKeyedLockReleaser<TKey>?[] _objects;
    private readonly AsyncKeyedLockDictionary<TKey> _dictionary;
    private int _count;

    public AsyncKeyedLockPool(AsyncKeyedLockDictionary<TKey> asyncKeyedLockDictionary, int capacity, int initialFill = -1)
    {
        _objects = new AsyncKeyedLockReleaser<TKey>[capacity];
        _dictionary = asyncKeyedLockDictionary;

        _count = initialFill < 0 ? capacity : Math.Min(initialFill, capacity);
        for (int i = 0; i < _count; ++i)
        {
            _objects[i] = CreateReleaser(default!);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private AsyncKeyedLockReleaser<TKey> CreateReleaser(TKey key) =>
        new(key, new SemaphoreSlim(_dictionary.MaxCount, _dictionary.MaxCount), _dictionary, initialReferenceCount: 0);

    public void Dispose()
    {
        for (int i = 0; i < _count; ++i)
        {
            _objects[i]!.SemaphoreSlim.Dispose();
            _objects[i] = null;
        }

        _count = 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public AsyncKeyedLockReleaser<TKey> GetObject(TKey key)
    {
#if NET9_0_OR_GREATER
        _lock.Enter();
#else
        Monitor.Enter(_objects);
#endif
        if (_count > 0)
        {
            int lastPos = --_count;
            var item = _objects[lastPos]!;
            _objects[lastPos] = null;
#if NET9_0_OR_GREATER
            _lock.Exit();
#else
            Monitor.Exit(_objects);
#endif
            item.Key = key;
            return item;
        }
#if NET9_0_OR_GREATER
        _lock.Exit();
#else
        Monitor.Exit(_objects);
#endif

        return CreateReleaser(key);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void PutObject(AsyncKeyedLockReleaser<TKey> item)
    {
#if NET9_0_OR_GREATER
        _lock.Enter();
#else
        Monitor.Enter(_objects);
#endif
        if (_count < _objects.Length)
        {
            _objects[_count++] = item;
        }
#if NET9_0_OR_GREATER
        _lock.Exit();
#else
        Monitor.Exit(_objects);
#endif
    }
}
