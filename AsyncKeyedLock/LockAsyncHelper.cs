// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace AsyncKeyedLock;

internal static class LockAsyncHelper
{
    // Keep exception handling out of the inlinable LockAsync methods. A disposed
    // semaphore throws before returning a task, so surface the failure on await.
    internal static Task StartWait(SemaphoreSlim semaphore)
    {
        try
        {
            return semaphore.WaitAsync();
        }
        catch (Exception exception)
        {
            return Task.FromException(exception);
        }
    }

    internal static ValueTask<T> Complete<T>(Task wait, T releaser, bool continueOnCapturedContext)
    {
#if NETSTANDARD2_0
        if (wait.Status == TaskStatus.RanToCompletion)
#else
        if (wait.IsCompletedSuccessfully)
#endif
        {
            return new ValueTask<T>(releaser);
        }

        return new ValueTask<T>(
            AwaitWaitAsync(wait, releaser, continueOnCapturedContext));

        static async Task<T> AwaitWaitAsync(
            Task wait, T releaser, bool continueOnCapturedContext)
        {
            await wait.ConfigureAwait(continueOnCapturedContext);
            return releaser;
        }
    }

    // Match an async method's exception and cancellation semantics even if lookup or WaitAsync throws synchronously.
    internal static ValueTask<T> FromException<T>(Exception exception)
    {
        var builder = AsyncValueTaskMethodBuilder<T>.Create();
        builder.SetException(exception);
        return builder.Task;
    }
}
