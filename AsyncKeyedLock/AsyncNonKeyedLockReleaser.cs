// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AsyncKeyedLock;

/// <summary>
/// Represents an <see cref="IDisposable"/> for AsyncNonKeyedLocker.
/// </summary>
#if NET5_0_OR_GREATER
[SkipLocalsInit]
#endif
public readonly struct AsyncNonKeyedLockReleaser : IDisposable
{
    private readonly AsyncNonKeyedLocker _locker;

    internal AsyncNonKeyedLockReleaser(AsyncNonKeyedLocker locker)
    {
        _locker = locker;
    }

    /// <summary>
    /// Releases the <see cref="SemaphoreSlim"/> object once.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void Dispose() => _locker?._semaphoreSlim.Release();
}
