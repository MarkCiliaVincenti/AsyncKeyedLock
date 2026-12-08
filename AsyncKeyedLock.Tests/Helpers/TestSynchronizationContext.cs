// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace AsyncKeyedLock.Tests.Helpers;

internal class TestSynchronizationContext : SynchronizationContext
{
    public int LastPostThreadId { get; private set; }

    public override void Post(SendOrPostCallback d, object? state)
    {
        LastPostThreadId = Environment.CurrentManagedThreadId;
        d(state);
    }
}
