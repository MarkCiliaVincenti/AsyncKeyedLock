using Xunit;

namespace AsyncKeyedLock.Tests;

public class HashHelpersTests
{
    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 3)]
    [InlineData(2, 3)]
    [InlineData(3, 3)]
    [InlineData(17, 17)]
    [InlineData(18, 23)]
    [InlineData(107, 107)]
    [InlineData(108, 131)]
    [InlineData(7199374, 7199377)]
    public void GetPrime_MatchesExpected(int minimum, int expected)
    {
        Assert.Equal(expected, System.Collections.HashHelpers.GetPrime(minimum));
    }

    [Fact]
    public void GetPrime_NegativeThrows()
    {
        Assert.Throws<ArgumentException>(() =>
            System.Collections.HashHelpers.GetPrime(-1));
    }
}
