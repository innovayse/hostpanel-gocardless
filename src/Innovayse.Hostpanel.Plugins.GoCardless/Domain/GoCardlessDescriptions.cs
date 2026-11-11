namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>
/// The description a payment request carries, which GoCardless shows to the payer on its hosted pages.
/// </summary>
internal static class GoCardlessDescriptions
{
    /// <summary>
    /// The longest description in characters the plugin sends. It is a conservative limit chosen by the plugin, well
    /// below the lengths payment schemes accept, because the API reference states no length for this field: a longer
    /// invoice text is cut instead of risking a refused payment.
    /// </summary>
    public const int MaxLength = 100;

    /// <summary>Cuts a description to <see cref="MaxLength"/> characters without splitting a surrogate pair.</summary>
    /// <param name="description">The description.</param>
    /// <returns>The description itself when it is short enough, otherwise its first characters.</returns>
    public static string Fit(string description)
    {
        if (description.Length <= MaxLength)
        {
            return description;
        }

        var length = char.IsHighSurrogate(description[MaxLength - 1]) ? MaxLength - 1 : MaxLength;
        return description[..length];
    }
}
