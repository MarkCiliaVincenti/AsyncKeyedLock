// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AsyncKeyedLock;

/// <summary>
/// Represents an <see cref="IDisposable"/> for AsyncNonKeyedLocker with timeouts.
/// </summary>
#if NET5_0_OR_GREATER
[SkipLocalsInit]
#endif
public readonly struct AsyncNonKeyedLockTimeoutReleaser : IDisposable
{
    private readonly bool _enteredSemaphore;
    private readonly AsyncNonKeyedLocker _locker;

    internal AsyncNonKeyedLockTimeoutReleaser(AsyncNonKeyedLocker locker, bool enteredSemaphore)
    {
        _locker = locker;
        _enteredSemaphore = enteredSemaphore;
    }

    /// <summary>
    /// Gets a value indicating whether the semaphore was successfully entered.
    /// </summary>
    /// <value>
    /// <see langword="true"/> if the semaphore was successfully entered;
    /// otherwise, <see langword="false"/>.
    /// </value>
    public readonly bool EnteredSemaphore => _enteredSemaphore;

    /// <summary>
    /// Releases the <see cref="SemaphoreSlim"/> object once, depending on whether or not the semaphore was entered.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void Dispose()
    {
        if (_enteredSemaphore)
        {
            _locker._semaphoreSlim.Release();
        }
    }
}
