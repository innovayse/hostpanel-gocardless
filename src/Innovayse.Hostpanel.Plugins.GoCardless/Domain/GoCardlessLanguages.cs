namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>
/// The languages of the GoCardless hosted pages. The API reference only says the value is an ISO 639-1 code, so the
/// list is the one GoCardless publishes for the language of a customer; a language outside it is not sent, which keeps
/// the page in the default language instead of risking a refused flow.
/// </summary>
internal static class GoCardlessLanguages
{
    /// <summary>The ISO 639-1 codes GoCardless lists as customer languages.</summary>
    private static readonly HashSet<string> Supported = new(StringComparer.Ordinal)
    {
        "da", "de", "en", "es", "fr", "it", "nb", "pt", "sl", "sv",
    };

    /// <summary>Reads the host's language into one the hosted page takes.</summary>
    /// <param name="language">The host's language, in any case; may be <see langword="null"/>.</param>
    /// <returns>The lower case code when GoCardless takes it, otherwise <see langword="null"/>.</returns>
    public static string? Accept(string? language)
    {
        var code = language?.Trim().ToLowerInvariant();
        return code is not null && Supported.Contains(code) ? code : null;
    }
}
