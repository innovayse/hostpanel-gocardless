using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Domain;

/// <summary>The currencies of a billing request payment and their codes.</summary>
public sealed class GoCardlessCurrenciesTests
{
    /// <summary>A currency is found by its alphabetic code in any case, with the numeric code the host uses.</summary>
    /// <param name="alpha">The code as written.</param>
    /// <param name="expectedAlpha">The code of the currency found.</param>
    /// <param name="expectedNumeric">The numeric code of the currency found.</param>
    [Theory]
    [InlineData("EUR", "EUR", "978")]
    [InlineData("eur", "EUR", "978")]
    [InlineData("GBP", "GBP", "826")]
    [InlineData("gbp", "GBP", "826")]
    public void FromAlpha_SupportedCurrency_FindsIt(string alpha, string expectedAlpha, string expectedNumeric)
    {
        var currency = GoCardlessCurrencies.FromAlpha(alpha);

        Assert.NotNull(currency);
        Assert.Equal(expectedAlpha, currency.Alpha);
        Assert.Equal(expectedNumeric, currency.Numeric);
    }

    /// <summary>A currency the plugin does not take payments in, and a missing or blank code, find nothing.</summary>
    /// <param name="alpha">The code as written.</param>
    [Theory]
    [InlineData("USD")]
    [InlineData("AMD")]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void FromAlpha_OtherOrBlankCode_FindsNothing(string? alpha)
    {
        Assert.Null(GoCardlessCurrencies.FromAlpha(alpha));
    }
}
