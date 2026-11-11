namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>
/// The currencies a GoCardless billing request payment can be made in. GoCardless takes amounts as whole numbers of the
/// currency minor unit, which is the host's own unit, so there is no conversion to get wrong.
/// </summary>
internal static class GoCardlessCurrencies
{
    /// <summary>
    /// The currencies a billing request payment supports: pounds for payers in the UK and euros for payers in the euro
    /// area countries GoCardless supports for this kind of payment.
    /// </summary>
    private static readonly GoCardlessCurrency[] Supported =
    [
        new("EUR", "978"),
        new("GBP", "826"),
    ];

    /// <summary>Finds a currency by its alphabetic code.</summary>
    /// <param name="alpha">The code, in any case; may be <see langword="null"/>.</param>
    /// <returns>The currency, or <see langword="null"/> when the plugin does not take payments in it.</returns>
    public static GoCardlessCurrency? FromAlpha(string? alpha)
    {
        return Supported.FirstOrDefault(c => string.Equals(c.Alpha, alpha, StringComparison.OrdinalIgnoreCase));
    }
}
