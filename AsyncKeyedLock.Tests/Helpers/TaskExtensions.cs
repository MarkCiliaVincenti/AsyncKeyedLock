// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if !NET6_0_OR_GREATER
namespace AsyncKeyedLock.Tests.Helpers;

internal static class TaskExtensions
{
    public static async Task<T> WaitAsync<T>(this Task<T> task, TimeSpan timeout)
    {
        using var timer = new CancellationTokenSource();
        if (await Task.WhenAny(task, Task.Delay(timeout, timer.Token)) != task)
        {
            throw new TimeoutException();
        }

        timer.Cancel();
        return await task;
    }
}
#endif
