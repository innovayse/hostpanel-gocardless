namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>
/// A billing request as the plugin understands it, free of any wire format. Its id is the gateway order id of this
/// plugin, which the host stores and asks about later.
/// </summary>
/// <param name="Id">The billing request id, beginning with <c>BRQ</c>.</param>
/// <param name="Status">
/// The billing request status word exactly as GoCardless wrote it, for example <c>fulfilled</c>.
/// </param>
/// <param name="PaymentId">
/// The id of the payment created from the billing request, or <see langword="null"/> while there is none.
/// </param>
/// <param name="MandateId">
/// The id of the mandate created from the billing request's mandate request, or <see langword="null"/> while there is
/// none, which is also the case for a billing request that asked for no mandate.
/// </param>
internal sealed record GoCardlessBillingRequest(string? Id, string? Status, string? PaymentId, string? MandateId = null)
{
    /// <summary>
    /// Tells whether this answer is for the billing request that was asked about. Every use of an answer checks it
    /// first, so an answer for another billing request is never read, paid or refunded as the asked one.
    /// </summary>
    /// <param name="requestedId">The billing request id the host asked about.</param>
    /// <returns><see langword="true"/> when the answer carries exactly that id.</returns>
    public bool IsFor(string requestedId)
    {
        return string.Equals(Id, requestedId, StringComparison.Ordinal);
    }
}
