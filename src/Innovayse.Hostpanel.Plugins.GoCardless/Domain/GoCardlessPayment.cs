namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>A payment as the plugin understands it, free of any wire format.</summary>
/// <param name="Id">
/// The payment id, beginning with <c>PM</c>; the transaction id the host is given for a paid payment.
/// </param>
/// <param name="Status">The payment status word exactly as GoCardless wrote it, for example <c>confirmed</c>.</param>
/// <param name="Amount">
/// The payment amount in minor units as GoCardless reports it, or <see langword="null"/> when missing.
/// </param>
/// <param name="AmountRefunded">
/// The amount already refunded in minor units as GoCardless reports it, or <see langword="null"/> when missing.
/// </param>
/// <param name="CurrencyCode">
/// The alphabetic currency code of the payment, or <see langword="null"/> when missing.
/// </param>
/// <param name="ChargeKey">
/// The host's idempotency key of a stored charge, kept in the metadata of the payment so the charge can be found again,
/// or <see langword="null"/> for a payment that is not one.
/// </param>
/// <param name="MandateId">
/// The id of the mandate the payment is taken against, or <see langword="null"/> when GoCardless did not report it.
/// </param>
internal sealed record GoCardlessPayment(
    string? Id,
    string? Status,
    long? Amount,
    long? AmountRefunded,
    string? CurrencyCode,
    string? ChargeKey = null,
    string? MandateId = null)
{
    /// <summary>
    /// Tells whether this answer is for the payment that was asked about. Every use of an answer checks it first, so an
    /// answer for another payment is never paid or refunded in the name of the one asked for.
    /// </summary>
    /// <param name="requestedId">The payment id the billing request names.</param>
    /// <returns><see langword="true"/> when the answer carries exactly that id.</returns>
    public bool IsFor(string requestedId)
    {
        return string.Equals(Id, requestedId, StringComparison.Ordinal);
    }
}
