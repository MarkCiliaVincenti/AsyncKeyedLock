using Xunit;

namespace AsyncKeyedLock.Tests;

public class HashHelpersTests
{
    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 3)]
    [InlineData(2, 3)]
    [InlineData(3, 3)]
    [InlineData(4, 7)]
    [InlineData(17, 17)]
    [InlineData(18, 23)]
    [InlineData(107, 107)]
    [InlineData(108, 131)]
    [InlineData(238, 239)]
    [InlineData(239, 239)]
    [InlineData(240, 293)]
    [InlineData(292, 293)]
    [InlineData(293, 293)]
    [InlineData(294, 353)]
    [InlineData(5_999_471, 5_999_471)]
    [InlineData(5_999_472, 7_199_369)]
    [InlineData(7_199_368, 7_199_369)]
    [InlineData(7_199_369, 7_199_369)]
    public void GetPrime_MatchesExpected(int minimum, int expected)
    {
        Assert.Equal(expected, System.Collections.HashHelpers.GetPrime(minimum));
    }

    [Theory]
    [InlineData(7_199_370, 7_199_371)]
    [InlineData(7_199_374, 7_199_377)]
    [InlineData(7_199_378, 7_199_383)] // Skip a multiple of three and reject a multiple of seven.
    [InlineData(7_200_493, 7_200_511)] // The minimum is prime but is 1 modulo HashPrime.
    [InlineData(7_203_852, 7_203_857)] // The search crosses 2,684 squared.
    [InlineData(2_147_483_587, 2_147_483_587)]
    [InlineData(2_147_483_588, 2_147_483_629)]
    [InlineData(int.MaxValue - 1, int.MaxValue)]
    [InlineData(int.MaxValue, int.MaxValue)]
    public void GetPrime_AboveTable_MatchesExpected(int minimum, int expected)
    {
        Assert.Equal(expected, System.Collections.HashHelpers.GetPrime(minimum));
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    public void GetPrime_NegativeThrows(int minimum)
    {
        Assert.Throws<ArgumentException>(() =>
            System.Collections.HashHelpers.GetPrime(minimum));
    }
}
