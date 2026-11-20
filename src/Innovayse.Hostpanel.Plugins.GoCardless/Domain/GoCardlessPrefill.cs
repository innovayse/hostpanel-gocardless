namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>
/// What the hosted page is prefilled with: the payer's e-mail address and the language of the page. Both are optional,
/// and a language GoCardless is not known to take is dropped, so a prefill cannot make the page refuse the payer.
/// </summary>
/// <param name="Email">The payer's e-mail address, or <see langword="null"/>; personal data, never logged.</param>
/// <param name="Language">The ISO 639-1 language of the page, or <see langword="null"/> for the default one.</param>
internal sealed record GoCardlessPrefill(string? Email, string? Language)
{
    /// <summary>Gets a prefill that sends nothing.</summary>
    public static GoCardlessPrefill None { get; } = new(null, null);

    /// <summary>Builds the prefill of a payment from what the host knows.</summary>
    /// <param name="email">The payer's e-mail address; blank means unknown.</param>
    /// <param name="language">The host's language for the payment page; one GoCardless does not take is dropped.</param>
    /// <returns>The prefill.</returns>
    public static GoCardlessPrefill From(string? email, string? language)
    {
        var address = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        return new GoCardlessPrefill(address, GoCardlessLanguages.Accept(language));
    }
}
