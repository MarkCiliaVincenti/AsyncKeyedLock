// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AsyncKeyedLock;

/// <summary>
/// Represents an <see cref="IDisposable"/> for AsyncKeyedLock with timeouts.
/// </summary>
#if NET5_0_OR_GREATER
[SkipLocalsInit]
#endif
public sealed class StripedAsyncKeyedLockTimeoutReleaser : IDisposable
{
    private readonly StripedAsyncKeyedLockReleaser _releaser;

    internal StripedAsyncKeyedLockTimeoutReleaser(bool enteredSemaphore, StripedAsyncKeyedLockReleaser releaser)
    {
        EnteredSemaphore = enteredSemaphore;
        _releaser = releaser;
    }

    /// <summary>
    /// Gets a value indicating whether the semaphore was successfully entered.
    /// </summary>
    /// <value>
    /// <see langword="true"/> if the semaphore was successfully entered;
    /// otherwise, <see langword="false"/>.
    /// </value>
    public bool EnteredSemaphore { get; internal set; }

    /// <summary>
    /// Releases the <see cref="SemaphoreSlim"/> object once, depending on whether or not the semaphore was entered.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose()
    {
        if (EnteredSemaphore)
        {
            _releaser.Dispose();
        }
    }
}
