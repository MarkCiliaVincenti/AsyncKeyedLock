// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;

namespace AsyncKeyedLock;

/// <summary>
/// A disposable that does absolutely nothing.
/// </summary>
public sealed class EmptyDisposable : IDisposable
{
    /// <summary>
    /// Performs no action.
    /// </summary>
    public void Dispose()
    {
    }
}
