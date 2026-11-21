using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Domain;

/// <summary>What the hosted page is prefilled with, built from what the host knows.</summary>
public sealed class GoCardlessPrefillTests
{
    /// <summary>A known e-mail address is trimmed and a listed language is kept.</summary>
    [Fact]
    public void From_KnownEmailAndLanguage_KeepsBoth()
    {
        var prefill = GoCardlessPrefill.From(" payer@example.test ", "fr");

        Assert.Equal("payer@example.test", prefill.Email);
        Assert.Equal("fr", prefill.Language);
    }

    /// <summary>A blank e-mail address and a language GoCardless does not list send nothing.</summary>
    /// <param name="email">The host's e-mail address.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void From_BlankEmailAndUnlistedLanguage_SendsNothing(string? email)
    {
        var prefill = GoCardlessPrefill.From(email, "ru");

        Assert.Equal(GoCardlessPrefill.None, prefill);
    }

    /// <summary>A full name is split at its last word: the surname is the last word and the rest the first name.</summary>
    /// <param name="name">The payer's full name.</param>
    /// <param name="given">The expected first name.</param>
    /// <param name="family">The expected surname.</param>
    [Theory]
    [InlineData("Ada Lovelace", "Ada", "Lovelace")]
    [InlineData("  Mary   Ann  Smith ", "Mary Ann", "Smith")]
    [InlineData("Plato", "Plato", null)]
    public void From_PayerName_SplitsAtTheLastWord(string name, string given, string? family)
    {
        var prefill = GoCardlessPrefill.From(null, null, payerName: name);

        Assert.Equal(given, prefill.GivenName);
        Assert.Equal(family, prefill.FamilyName);
        Assert.True(prefill.HasCustomerDetails);
    }

    /// <summary>A blank name sends no name.</summary>
    /// <param name="name">The payer's name.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void From_BlankPayerName_SendsNoName(string? name)
    {
        var prefill = GoCardlessPrefill.From(null, null, payerName: name);

        Assert.Null(prefill.GivenName);
        Assert.Null(prefill.FamilyName);
        Assert.False(prefill.HasCustomerDetails);
    }

    /// <summary>A country that is two letters is upper-cased and any other value is dropped.</summary>
    /// <param name="country">The billing country.</param>
    /// <param name="expected">The expected code.</param>
    [Theory]
    [InlineData("de", "DE")]
    [InlineData(" Gb ", "GB")]
    [InlineData("DEU", null)]
    [InlineData("D", null)]
    [InlineData("1A", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void From_Country_KeepsOnlyATwoLetterCode(string? country, string? expected)
    {
        var prefill = GoCardlessPrefill.From(null, null, country: country);

        Assert.Equal(expected, prefill.CountryCode);
    }

    /// <summary>A phone number loses its separators and is kept only when it is digits with an optional plus.</summary>
    /// <param name="phone">The phone number as typed.</param>
    /// <param name="expected">The expected number.</param>
    [Theory]
    [InlineData("+49 (30) 123-456.78", "+493012345678")]
    [InlineData("0301234567", "0301234567")]
    [InlineData("12345", null)]
    [InlineData("+1234567890123456", null)]
    [InlineData("call me", null)]
    [InlineData("12-ab-345678", null)]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void From_Phone_KeepsOnlyANumber(string? phone, string? expected)
    {
        var prefill = GoCardlessPrefill.From(null, null, phone: phone);

        Assert.Equal(expected, prefill.PhoneNumber);
    }
}
