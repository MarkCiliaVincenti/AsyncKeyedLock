// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace AsyncKeyedLock;

internal static class TimeoutValidation
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Validate(int millisecondsTimeout)
    {
        if (millisecondsTimeout < Timeout.Infinite)
        {
            throw new ArgumentOutOfRangeException(nameof(millisecondsTimeout));
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Validate(TimeSpan timeout)
    {
        ValidateNegativeTimeout(timeout);

#if !NET10_0_OR_GREATER
        // An older target can run on .NET 10+, which accepts longer timeouts.
        const long firstInvalidTick = (int.MaxValue + 1L) * TimeSpan.TicksPerMillisecond;
        if (timeout.Ticks >= firstInvalidTick && Environment.Version.Major < 10)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout));
        }
#endif
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void ValidateNegativeTimeout(TimeSpan timeout)
    {
        // Check ticks before SemaphoreSlim can truncate a negative fraction to -1 or 0.
        if (timeout.Ticks < 0 && timeout != Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout));
        }
    }
}
