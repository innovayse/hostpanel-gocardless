using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The body of the create-billing-request call: the billing request under its plural name.</summary>
/// <param name="BillingRequests">The billing request to create.</param>
internal sealed record GoCardlessCreateBillingRequestWire(
    [property: JsonPropertyName(GoCardlessMembers.BillingRequests)] GoCardlessNewBillingRequestWire BillingRequests)
{
    /// <summary>
    /// Builds the body for one payment request, which the payer completes on GoCardless's hosted pages as an instant
    /// bank payment. With the fallback on, a payer whose bank cannot do that is offered a bank debit instead. The
    /// description is cut to <see cref="GoCardlessDescriptions.MaxLength"/> characters and is the order number when
    /// the host sent none.
    /// </summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="bankDebitFallback">Whether the payer may fall back to a bank debit.</param>
    /// <returns>The body.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The amount is zero, negative or does not fit.</exception>
    public static GoCardlessCreateBillingRequestWire From(
        PaymentInstruction instruction, GoCardlessCurrency currency, bool bankDebitFallback)
    {
        var description = string.IsNullOrWhiteSpace(instruction.Description)
            ? instruction.OrderNumber
            : instruction.Description;
        var paymentRequest = new GoCardlessPaymentRequestWire(
            GoCardlessAmounts.ToWire(instruction.AmountMinor), currency.Alpha, GoCardlessDescriptions.Fit(description));
        var metadata = new GoCardlessOrderMetadataWire(instruction.OrderNumber);
        return new GoCardlessCreateBillingRequestWire(
            new GoCardlessNewBillingRequestWire(paymentRequest, bankDebitFallback, metadata));
    }
}
