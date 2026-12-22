// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AsyncKeyedLock;

/// <summary>
/// Represents an <see cref="IDisposable"/> for AsyncKeyedLock with timeouts.
/// </summary>
/// <typeparam name="TKey">The type of key used to identify a lock.</typeparam>
/// <remarks>
/// Creates a releaser that only disposes the <see cref="SemaphoreSlim"/> if enteredSemaphore is true.
/// </remarks>
/// <param name="enteredSemaphore">If set to true, will dispose the <see cref="SemaphoreSlim"/>.</param>
/// <param name="releaser">The <see cref="AsyncKeyedLockReleaser{TKey}"/> releaser.</param>
#if NET5_0_OR_GREATER
[SkipLocalsInit]
#endif
public sealed class AsyncKeyedLockTimeoutReleaser<TKey>(bool enteredSemaphore, AsyncKeyedLockReleaser<TKey> releaser) : IDisposable
    where TKey : notnull
{
    private readonly AsyncKeyedLockReleaser<TKey> _releaser = releaser;

    /// <summary>
    /// Gets a value indicating whether the semaphore was successfully entered.
    /// </summary>
    /// <value>
    /// <see langword="true"/> if the semaphore was successfully entered;
    /// otherwise, <see langword="false"/>.
    /// </value>
    public bool EnteredSemaphore => enteredSemaphore;

    /// <summary>
    /// Releases the <see cref="SemaphoreSlim"/> object once, depending on whether the semaphore was entered.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose()
    {
        _releaser.Dispose(EnteredSemaphore);
    }
}
