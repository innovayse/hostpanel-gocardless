using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Domain;

/// <summary>The languages of the hosted page the plugin sends, and the ones it leaves to GoCardless's default.</summary>
public sealed class GoCardlessLanguagesTests
{
    /// <summary>A language GoCardless lists is sent, written in lower case, whatever case the host used.</summary>
    /// <param name="language">The host's language.</param>
    /// <param name="expected">The code that is sent.</param>
    [Theory]
    [InlineData("en", "en")]
    [InlineData("FR", "fr")]
    [InlineData(" de ", "de")]
    [InlineData("nb", "nb")]
    public void Accept_ListedLanguage_IsSentInLowerCase(string language, string expected)
    {
        Assert.Equal(expected, GoCardlessLanguages.Accept(language));
    }

    /// <summary>A language outside the list, a region form and a blank value are not sent.</summary>
    /// <param name="language">The host's language.</param>
    [Theory]
    [InlineData("ru")]
    [InlineData("hy")]
    [InlineData("en-GB")]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void Accept_OtherLanguage_IsNotSent(string? language)
    {
        Assert.Null(GoCardlessLanguages.Accept(language));
    }
}
