namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>Reads GoCardless's lower-case, underscore separated status words into this plugin's enums.</summary>
internal static class GoCardlessWire
{
    /// <summary>The separator GoCardless puts between the words of a status, which the enum member names leave out.</summary>
    private const string WordSeparator = "_";

    /// <summary>
    /// Reads a status word such as <c>paid_out</c> into the enum member named <c>PaidOut</c>. A word that is empty,
    /// numeric or not a member answers <paramref name="unknown"/>, so a status GoCardless adds later never throws and
    /// never counts as success.
    /// </summary>
    /// <typeparam name="TEnum">The status enum.</typeparam>
    /// <param name="raw">The status word as GoCardless sent it; may be <see langword="null"/>.</param>
    /// <param name="unknown">The member to answer for a word that is not understood.</param>
    /// <returns>The member that names the word, or <paramref name="unknown"/>.</returns>
    public static TEnum Parse<TEnum>(string? raw, TEnum unknown)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrEmpty(raw) || char.IsDigit(raw[0]))
        {
            return unknown;
        }

        var joined = raw.Replace(WordSeparator, string.Empty, StringComparison.Ordinal);
        return Enum.TryParse(joined, true, out TEnum value) && Enum.IsDefined(value) ? value : unknown;
    }
}
