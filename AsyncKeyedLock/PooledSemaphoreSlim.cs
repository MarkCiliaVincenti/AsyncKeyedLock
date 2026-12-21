// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Threading;

namespace AsyncKeyedLock;

// This semaphore and its releaser are always pooled together. Keeping the stamp
// here leaves unpooled releasers and dictionary nodes at their original size.
internal sealed class PooledSemaphoreSlim(int maxCount) : SemaphoreSlim(maxCount, maxCount)
{
    private long _generation;

    internal long Generation
    {
        get => Volatile.Read(ref _generation);
        set => Volatile.Write(ref _generation, value);
    }
}
