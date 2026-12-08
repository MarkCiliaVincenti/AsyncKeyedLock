using Xunit;

namespace AsyncKeyedLock.Tests.Helpers;

internal static class ConcurrencyAssertions
{
    internal static async Task AllowsTwoAcquisitionsPerKeyAsync(Func<int, CancellationToken, ValueTask<IDisposable>> acquire)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var otherKey = await acquire(2, timeout.Token);
        using var first = await acquire(1, timeout.Token);

        Task<IDisposable> third;
        using (await acquire(1, timeout.Token))
        {
            third = acquire(1, timeout.Token).AsTask();
            Assert.False(third.IsCompleted);
        }

        using var acquiredAfterRelease = await third;
    }
}
