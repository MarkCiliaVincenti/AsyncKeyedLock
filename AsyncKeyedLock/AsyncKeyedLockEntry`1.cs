// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace AsyncKeyedLock;

// The dictionary copies the generation with the reference. Reading the
// generation from the releaser after lookup would miss reuse during lookup.
internal readonly struct AsyncKeyedLockEntry<TKey>(AsyncKeyedLockReleaser<TKey> releaser, int generation)
    where TKey : notnull
{
    internal AsyncKeyedLockReleaser<TKey> Releaser { get; } = releaser;
    internal int Generation { get; } = generation;

    internal bool IsActive => Releaser.IsActive(Generation);

    internal bool TryAddReference() => Releaser.TryAddReference(Generation);
}
