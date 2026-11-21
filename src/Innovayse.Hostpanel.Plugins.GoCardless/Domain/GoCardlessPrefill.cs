using System.Text.RegularExpressions;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>
/// What the hosted page is prefilled with: the payer's e-mail address, name, country and phone number, and the language
/// of the page. Every member is optional. A value the page is not known to take is dropped, so a prefill cannot make the
/// page refuse the payer; GoCardless stores the rest unvalidated and the payer reviews it before completing the form.
/// </summary>
/// <param name="Email">The payer's e-mail address, or <see langword="null"/>; personal data, never logged.</param>
/// <param name="Language">The ISO 639-1 language of the page, or <see langword="null"/> for the default one.</param>
/// <param name="GivenName">The payer's first name, or <see langword="null"/>; personal data, never logged.</param>
/// <param name="FamilyName">The payer's surname, or <see langword="null"/>; personal data, never logged.</param>
/// <param name="CountryCode">The two-letter ISO 3166-1 country code, or <see langword="null"/>.</param>
/// <param name="PhoneNumber">The payer's phone number, or <see langword="null"/>; personal data, never logged.</param>
internal sealed record GoCardlessPrefill(
    string? Email,
    string? Language,
    string? GivenName = null,
    string? FamilyName = null,
    string? CountryCode = null,
    string? PhoneNumber = null)
{
    /// <summary>The longest phone number E.164 allows, in digits, country code included.</summary>
    private const int MaxPhoneDigits = 15;

    /// <summary>The shortest run of digits that can be a phone number.</summary>
    private const int MinPhoneDigits = 6;

    /// <summary>The characters people put inside a phone number for reading, which carry no meaning.</summary>
    private static readonly Regex PhoneSeparators = new(@"[\s().\-]", RegexOptions.Compiled);

    /// <summary>A phone number once its separators are gone: an optional plus and digits only.</summary>
    private static readonly Regex PhoneShape = new(
        $@"^\+?[0-9]{{{MinPhoneDigits},{MaxPhoneDigits}}}$", RegexOptions.Compiled);

    /// <summary>Gets a prefill that sends nothing.</summary>
    public static GoCardlessPrefill None { get; } = new(null, null);

    /// <summary>Gets a value telling whether any customer detail (everything but the language) is to be sent.</summary>
    public bool HasCustomerDetails =>
        Email is not null || GivenName is not null || FamilyName is not null
        || CountryCode is not null || PhoneNumber is not null;

    /// <summary>Builds the prefill of a payment from what the host knows.</summary>
    /// <param name="email">The payer's e-mail address; blank means unknown.</param>
    /// <param name="language">The host's language for the payment page; one GoCardless does not take is dropped.</param>
    /// <param name="payerName">
    /// The payer's full name; blank means unknown. The last word is the surname and what comes before it the first name,
    /// and a single word is a first name.
    /// </param>
    /// <param name="phone">The payer's phone number; one that is not digits with an optional plus is dropped.</param>
    /// <param name="country">The payer's billing country; one that is not a two-letter code is dropped.</param>
    /// <returns>The prefill.</returns>
    public static GoCardlessPrefill From(
        string? email, string? language, string? payerName = null, string? phone = null, string? country = null)
    {
        var address = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        var (givenName, familyName) = SplitName(payerName);
        return new GoCardlessPrefill(
            address, GoCardlessLanguages.Accept(language), givenName, familyName, CleanCountry(country), CleanPhone(phone));
    }

    /// <summary>Splits a full name into a first name and a surname.</summary>
    /// <param name="payerName">The full name, or <see langword="null"/>.</param>
    /// <returns>The first name and the surname; each is <see langword="null"/> when there is nothing for it.</returns>
    private static (string? GivenName, string? FamilyName) SplitName(string? payerName)
    {
        var words = payerName?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words is null || words.Length == 0)
        {
            return (null, null);
        }

        return words.Length == 1
            ? (words[0], null)
            : (string.Join(' ', words[..^1]), words[^1]);
    }

    /// <summary>Reads a country into a two-letter upper case code.</summary>
    /// <param name="country">The country as the host holds it, or <see langword="null"/>.</param>
    /// <returns>The code, or <see langword="null"/> when it is not two ASCII letters.</returns>
    private static string? CleanCountry(string? country)
    {
        var code = country?.Trim().ToUpperInvariant();
        return code is { Length: 2 } && code.All(char.IsAsciiLetterUpper) ? code : null;
    }

    /// <summary>Reads a phone number into digits with an optional leading plus.</summary>
    /// <param name="phone">The phone number as the payer typed it, or <see langword="null"/>.</param>
    /// <returns>The number without spaces, dots, dashes and brackets, or <see langword="null"/> when it is not a number.</returns>
    private static string? CleanPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        var number = PhoneSeparators.Replace(phone.Trim(), string.Empty);
        return PhoneShape.IsMatch(number) ? number : null;
    }
}
