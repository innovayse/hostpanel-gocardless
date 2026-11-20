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
}
