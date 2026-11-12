namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>
/// The amounts GoCardless takes and reports: whole numbers of the currency minor unit that fit a 32-bit integer. The
/// host works in <see langword="long"/> minor units, so an amount outside that range is refused instead of being
/// wrapped around into a different amount.
/// </summary>
internal static class GoCardlessAmounts
{
    /// <summary>The largest amount in minor units GoCardless accepts or reports, the largest 32-bit integer.</summary>
    public const long MaxMinor = int.MaxValue;

    /// <summary>Checks an amount the host wants to send and narrows it to the integer GoCardless takes.</summary>
    /// <param name="amountMinor">The amount in minor units; positive.</param>
    /// <returns>The same amount as a 32-bit integer.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="amountMinor"/> is zero, negative or above <see cref="MaxMinor"/>.
    /// </exception>
    public static int ToWire(long amountMinor)
    {
        if (amountMinor <= 0 || amountMinor > MaxMinor)
        {
            throw new ArgumentOutOfRangeException(
                nameof(amountMinor), amountMinor, "An amount must be above zero and fit a 32-bit integer.");
        }

        return (int)amountMinor;
    }

    /// <summary>Reads the amount GoCardless reports for a payment.</summary>
    /// <param name="value">The value as GoCardless wrote it; may be <see langword="null"/>.</param>
    /// <returns>
    /// The amount in minor units, or <see langword="null"/> when it is missing, zero, negative or above
    /// <see cref="MaxMinor"/>.
    /// </returns>
    public static long? ReadPositive(long? value)
    {
        return value is > 0 and <= MaxMinor ? value : null;
    }

    /// <summary>Reads a total GoCardless reports, such as the amount already refunded, which may be zero.</summary>
    /// <param name="value">The value as GoCardless wrote it; may be <see langword="null"/>.</param>
    /// <returns>
    /// The total in minor units, or <see langword="null"/> when it is missing, negative or above
    /// <see cref="MaxMinor"/>.
    /// </returns>
    public static long? ReadTotal(long? value)
    {
        return value is >= 0 and <= MaxMinor ? value : null;
    }
}
