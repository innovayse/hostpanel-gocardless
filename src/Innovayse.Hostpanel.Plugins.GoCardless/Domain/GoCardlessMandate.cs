using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>
/// A Direct Debit mandate as the plugin understands it, free of any wire format. It is the stored payment method of the
/// host: its id is the method reference.
/// </summary>
/// <param name="Id">The mandate id, beginning with <c>MD</c>.</param>
/// <param name="Status">The mandate status word exactly as GoCardless wrote it, for example <c>active</c>.</param>
/// <param name="CustomerId">The id of the customer the mandate belongs to, or <see langword="null"/> when missing.</param>
/// <param name="BankAccountId">
/// The id of the customer bank account the mandate debits, or <see langword="null"/> when missing.
/// </param>
internal sealed record GoCardlessMandate(string? Id, string? Status, string? CustomerId, string? BankAccountId)
{
    /// <summary>
    /// Gets a value indicating whether a payment can be taken against the mandate: it is pending submission, submitted
    /// or active. A status this plugin does not know is not usable, so nothing is charged against it.
    /// </summary>
    public bool IsUsable =>
        GoCardlessStatusWords.Parse(Status, GoCardlessMandateStatus.Unknown)
            is GoCardlessMandateStatus.PendingSubmission
            or GoCardlessMandateStatus.Submitted
            or GoCardlessMandateStatus.Active;

    /// <summary>
    /// Tells whether this answer is for the mandate that was asked about, so an answer for another mandate is never
    /// listed, cancelled or charged in the name of the one asked for.
    /// </summary>
    /// <param name="requestedId">The mandate id the host asked about.</param>
    /// <returns><see langword="true"/> when the answer carries exactly that id.</returns>
    public bool IsFor(string requestedId)
    {
        return string.Equals(Id, requestedId, StringComparison.Ordinal);
    }

    /// <summary>Tells whether the mandate belongs to a customer, so one customer's method is never used for another.</summary>
    /// <param name="customerId">The customer id the host asked about.</param>
    /// <returns><see langword="true"/> when the mandate names exactly that customer.</returns>
    public bool BelongsTo(string customerId)
    {
        return string.Equals(CustomerId, customerId, StringComparison.Ordinal);
    }
}
