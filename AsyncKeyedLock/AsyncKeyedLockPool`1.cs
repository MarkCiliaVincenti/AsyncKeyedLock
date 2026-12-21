// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AsyncKeyedLock;

internal sealed class AsyncKeyedLockPool<TKey> : IDisposable
    where TKey : notnull
{
#if NET9_0_OR_GREATER
    private readonly Lock _lock = new();
#endif
    private readonly List<AsyncKeyedLockReleaser<TKey>> _objects;
    private readonly Func<TKey, AsyncKeyedLockReleaser<TKey>> _objectGenerator;
    private readonly int _capacity;
    private long _reuseVersion;

    public AsyncKeyedLockPool(AsyncKeyedLockDictionary<TKey> asyncKeyedLockDictionary, int capacity, int initialFill = -1)
    {
        _capacity = capacity;
        _objects = [with(capacity)];
        _objectGenerator = (key) => new AsyncKeyedLockReleaser<TKey>(
            key,
            new SemaphoreSlim(asyncKeyedLockDictionary.MaxCount, asyncKeyedLockDictionary.MaxCount),
            asyncKeyedLockDictionary);

        int count = initialFill < 0 ? capacity : Math.Min(initialFill, capacity);
        for (int i = 0; i < count; ++i)
        {
            _objects.Add(_objectGenerator(default!));
        }
    }

    internal long ReuseVersion => Volatile.Read(ref _reuseVersion);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool UnchangedSince(long version) => version != long.MaxValue && version == ReuseVersion;

    public void Dispose()
    {
        foreach (var releaser in _objects)
        {
            releaser.SemaphoreSlim.Dispose();
        }

        _objects.Clear();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public AsyncKeyedLockReleaser<TKey> GetObject(TKey key)
    {
#if NET9_0_OR_GREATER
        _lock.Enter();
#else
        Monitor.Enter(_objects);
#endif
        if (_objects.Count > 0)
        {
            int lastPos = _objects.Count - 1;
            var item = _objects[lastPos];
            _objects.RemoveAt(lastPos);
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

        return _objectGenerator(key);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void PutObject(AsyncKeyedLockReleaser<TKey> item)
    {
#if NET9_0_OR_GREATER
        _lock.Enter();
#else
        Monitor.Enter(_objects);
#endif
        if (_objects.Count < _capacity)
        {
            // The pool lock serializes writers. Publish the change before any
            // renter can take the object. Saturation permanently enables key
            // validation instead of allowing an old version to match again.
            if (_reuseVersion != long.MaxValue)
            {
                Volatile.Write(ref _reuseVersion, _reuseVersion + 1);
            }

            _objects.Add(item);
        }
#if NET9_0_OR_GREATER
        _lock.Exit();
#else
        Monitor.Exit(_objects);
#endif
    }
}
