// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if NET8_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace AsyncKeyedLock;

internal static class ConfigureAwaitOptionsHelper
{
    // Validate before starting a wait. ConfigureAwait can throw after WaitAsync has
    // taken a permit, and suppressing cancellation can make a failed wait look successful.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Validate(ConfigureAwaitOptions configureAwaitOptions)
    {
        const ConfigureAwaitOptions supported = ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.ForceYielding;
        if ((configureAwaitOptions & ~supported) != 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(configureAwaitOptions),
                configureAwaitOptions,
                "Only None, ContinueOnCapturedContext, ForceYielding and their combinations are supported.");
        }
    }
}
#endif
