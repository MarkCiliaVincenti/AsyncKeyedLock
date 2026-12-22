// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using FluentAssertions;
using Xunit;

namespace AsyncKeyedLock.Tests;

public class ReleaseRegressionTests
{
    [Theory]
    [InlineData(nameof(AsyncKeyedLocker<string>.IsInUse))]
    [InlineData(nameof(AsyncKeyedLocker<string>.GetCurrentCount))]
    [InlineData(nameof(AsyncKeyedLocker<string>.GetRemainingCount))]
    public async Task StatusReadCannotKeepReleasedKeyInUse(string query)
    {
        var comparing = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var resume = new ManualResetEventSlim();
        var comparer = new PausingComparer(() =>
        {
            comparing.TrySetResult(true);
            if (!resume.Wait(TimeSpan.FromSeconds(10)))
            {
                throw new TimeoutException("The status read was never resumed.");
            }
        });
        using var locker = new AsyncKeyedLocker<string>(new AsyncKeyedLockOptions(poolSize: 1), comparer);
        var holder = await locker.LockAsync("X");
        var read = Task.Run(() =>
        {
            switch (query)
            {
                case nameof(AsyncKeyedLocker<string>.IsInUse):
                    locker.IsInUse("x");
                    break;
                case nameof(AsyncKeyedLocker<string>.GetCurrentCount):
                    locker.GetCurrentCount("x");
                    break;
                default:
                    locker.GetRemainingCount("x");
                    break;
            }
        });

        try
        {
            // Some implementations finish the read without a second comparison.
            await Task.WhenAny(read, comparing.Task);
            holder.Dispose();
            locker.IsInUse("X").Should().BeFalse("only a status reader can still be active");
        }
        finally
        {
            resume.Set();
            await read;
        }

        locker.Index.Should().BeEmpty();
    }

    [Fact]
    public void KeyedLongTimeoutMatchesRunningSemaphore()
    {
        var timeout = TimeSpan.FromDays(30);
        using var semaphore = new SemaphoreSlim(1, 1);
        using var locker = new AsyncKeyedLocker<int>();
        var expected = Record.Exception(() =>
        {
            semaphore.Wait(timeout);
        });
        Action wait = () =>
        {
            using var lease = locker.LockOrNull(1, timeout);
            lease.Should().NotBeNull();
        };

        if (expected is ArgumentOutOfRangeException)
        {
            wait.Should().ThrowExactly<ArgumentOutOfRangeException>();
        }
        else
        {
            expected.Should().BeNull();
            wait.Should().NotThrow();
        }

        locker.Index.Should().BeEmpty();
    }

    [Fact]
    public void StripedRejectsInvalidMillisecondsWithAndWithoutCancellation()
    {
        using var locker = new StripedAsyncKeyedLocker<int>(3);
        Action wait = () =>
        {
            using var lease = locker.LockOrNull(1, -2);
        };
        Action cancellableWait = () =>
        {
            using var lease = locker.LockOrNull(1, -2, CancellationToken.None);
        };

        wait.Should().ThrowExactly<ArgumentOutOfRangeException>();
        cancellableWait.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void NonKeyedRejectsInvalidMillisecondsWithAndWithoutCancellation()
    {
        using var locker = new AsyncNonKeyedLocker();
        Action wait = () =>
        {
            using var lease = locker.LockOrNull(-2);
        };
        Action cancellableWait = () =>
        {
            using var lease = locker.LockOrNull(-2, CancellationToken.None);
        };

        wait.Should().ThrowExactly<ArgumentOutOfRangeException>();
        cancellableWait.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    private sealed class PausingComparer(Action pause) : IEqualityComparer<string>
    {
        private int _comparisons;

        public bool Equals(string? x, string? y)
        {
            // First the dictionary locates the entry, then the locker validates the pooled key.
            // Same-reference comparisons during removal must never pause the releasing thread.
            if (!ReferenceEquals(x, y) && Interlocked.Increment(ref _comparisons) == 2)
            {
                pause();
            }

            return StringComparer.OrdinalIgnoreCase.Equals(x, y);
        }

        public int GetHashCode(string obj) => StringComparer.OrdinalIgnoreCase.GetHashCode(obj);
    }
}
