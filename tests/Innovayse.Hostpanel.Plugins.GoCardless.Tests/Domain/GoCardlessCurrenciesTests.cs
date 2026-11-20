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

    /// <summary>A currency is found by the numeric code of the host.</summary>
    /// <param name="numeric">The numeric code.</param>
    /// <param name="expectedAlpha">The code of the currency found.</param>
    [Theory]
    [InlineData("978", "EUR")]
    [InlineData("826", "GBP")]
    public void FromNumeric_SupportedCode_FindsTheCurrency(string numeric, string expectedAlpha)
    {
        Assert.Equal(expectedAlpha, GoCardlessCurrencies.FromNumeric(numeric)?.Alpha);
    }

    /// <summary>An unsupported, blank or misspelt numeric code finds nothing.</summary>
    /// <param name="numeric">The numeric code.</param>
    [Theory]
    [InlineData("840")]
    [InlineData("051")]
    [InlineData("EUR")]
    [InlineData(" 978")]
    [InlineData("")]
    [InlineData(null)]
    public void FromNumeric_OtherCode_FindsNothing(string? numeric)
    {
        Assert.Null(GoCardlessCurrencies.FromNumeric(numeric));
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
