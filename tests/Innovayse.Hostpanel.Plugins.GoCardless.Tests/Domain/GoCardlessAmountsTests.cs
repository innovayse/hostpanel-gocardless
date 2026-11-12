using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Domain;

/// <summary>Amounts in minor units: nothing is rounded, wrapped around or taken from an unreadable value.</summary>
public sealed class GoCardlessAmountsTests
{
    /// <summary>The limit is the largest 32-bit integer, which is what GoCardless takes.</summary>
    [Fact]
    public void MaxMinor_Limit_IsTheLargestThirtyTwoBitInteger()
    {
        Assert.Equal(int.MaxValue, GoCardlessAmounts.MaxMinor);
    }

    /// <summary>An amount inside the range is sent as it is, up to and including the limit.</summary>
    /// <param name="amountMinor">The amount in minor units.</param>
    [Theory]
    [InlineData(1L)]
    [InlineData(1050L)]
    [InlineData(2147483647L)]
    public void ToWire_AmountInRange_KeepsIt(long amountMinor)
    {
        Assert.Equal(amountMinor, GoCardlessAmounts.ToWire(amountMinor));
    }

    /// <summary>An amount that is zero, negative or above the limit is refused, never wrapped around.</summary>
    /// <param name="amountMinor">The amount in minor units.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(int.MaxValue + 1L)]
    [InlineData(long.MaxValue)]
    [InlineData(long.MinValue)]
    public void ToWire_AmountOutOfRange_Refuses(long amountMinor)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GoCardlessAmounts.ToWire(amountMinor));
    }

    /// <summary>A reported payment amount is read only when it is positive and inside the range.</summary>
    /// <param name="value">The reported value.</param>
    /// <param name="expected">The amount read, or <see langword="null"/>.</param>
    [Theory]
    [InlineData(null, null)]
    [InlineData(0L, null)]
    [InlineData(-1L, null)]
    [InlineData(1L, 1L)]
    [InlineData(2147483647L, 2147483647L)]
    [InlineData(int.MaxValue + 1L, null)]
    public void ReadPositive_ReportedAmount_ReadsOnlyAKnownPositiveOne(long? value, long? expected)
    {
        Assert.Equal(expected, GoCardlessAmounts.ReadPositive(value));
    }

    /// <summary>A reported total is read when it is zero or more and inside the range.</summary>
    /// <param name="value">The reported value.</param>
    /// <param name="expected">The total read, or <see langword="null"/>.</param>
    [Theory]
    [InlineData(null, null)]
    [InlineData(-1L, null)]
    [InlineData(0L, 0L)]
    [InlineData(400L, 400L)]
    [InlineData(2147483647L, 2147483647L)]
    [InlineData(int.MaxValue + 1L, null)]
    public void ReadTotal_ReportedTotal_ReadsOnlyAKnownOne(long? value, long? expected)
    {
        Assert.Equal(expected, GoCardlessAmounts.ReadTotal(value));
    }
}
