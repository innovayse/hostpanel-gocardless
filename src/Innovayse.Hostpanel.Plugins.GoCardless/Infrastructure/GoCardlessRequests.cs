using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure;

/// <summary>
/// Builds the JSON bodies this plugin sends to GoCardless. Every body wraps its resource under the resource's plural
/// name, as the API expects.
/// </summary>
internal static class GoCardlessRequests
{
    /// <summary>
    /// Builds the create-billing-request body: one payment request, which the payer completes on GoCardless's hosted
    /// pages as an instant bank payment. With the fallback on, a payer whose bank cannot do that is offered a bank
    /// debit instead. The description is cut to <see cref="GoCardlessDescriptions.MaxLength"/> characters.
    /// </summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="bankDebitFallback">Whether the payer may fall back to a bank debit.</param>
    /// <returns>The JSON body.</returns>
    public static string CreateBillingRequest(
        PaymentInstruction instruction, GoCardlessCurrency currency, bool bankDebitFallback)
    {
        var description = string.IsNullOrWhiteSpace(instruction.Description)
            ? instruction.OrderNumber
            : instruction.Description;
        var billingRequest = new JsonObject
        {
            [GoCardlessMembers.PaymentRequest] = new JsonObject
            {
                [GoCardlessMembers.Amount] = GoCardlessAmounts.ToWire(instruction.AmountMinor),
                [GoCardlessMembers.Currency] = currency.Alpha,
                [GoCardlessMembers.Description] = GoCardlessDescriptions.Fit(description),
            },
            [GoCardlessMembers.FallbackEnabled] = bankDebitFallback,
            [GoCardlessMembers.Metadata] = new JsonObject { [GoCardlessMembers.OrderNumber] = instruction.OrderNumber },
        };
        return new JsonObject { [GoCardlessMembers.BillingRequests] = billingRequest }.ToJsonString();
    }

    /// <summary>
    /// Builds the create-flow body: the hosted page flow of a billing request. The payer is sent back to the host's
    /// address when the flow ends and also when there is no way forward in it, whatever the outcome; the host reads the
    /// outcome from the status, not from the address.
    /// </summary>
    /// <param name="billingRequestId">The billing request id.</param>
    /// <param name="returnUrl">The address the payer is returned to.</param>
    /// <returns>The JSON body.</returns>
    public static string CreateFlow(string billingRequestId, string returnUrl)
    {
        var flow = new JsonObject
        {
            [GoCardlessMembers.RedirectUri] = returnUrl,
            [GoCardlessMembers.ExitUri] = returnUrl,
            [GoCardlessMembers.Links] = new JsonObject { [GoCardlessMembers.BillingRequest] = billingRequestId },
        };
        return new JsonObject { [GoCardlessMembers.BillingRequestFlows] = flow }.ToJsonString();
    }

    /// <summary>Builds the refund body for a payment.</summary>
    /// <param name="paymentId">The payment id.</param>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="totalAmountConfirmation">
    /// What the payment will have refunded in total once this refund is made, in minor units.
    /// </param>
    /// <param name="hostRefundId">The host's refund id to keep in the metadata.</param>
    /// <returns>The JSON body.</returns>
    public static string Refund(string paymentId, long amountMinor, long totalAmountConfirmation, string hostRefundId)
    {
        var refund = new JsonObject
        {
            [GoCardlessMembers.Amount] = GoCardlessAmounts.ToWire(amountMinor),
            [GoCardlessMembers.TotalAmountConfirmation] = GoCardlessAmounts.ToWire(totalAmountConfirmation),
            [GoCardlessMembers.Links] = new JsonObject { [GoCardlessMembers.Payment] = paymentId },
            [GoCardlessMembers.Metadata] = new JsonObject { [GoCardlessMembers.RefundId] = hostRefundId },
        };
        return new JsonObject { [GoCardlessMembers.Refunds] = refund }.ToJsonString();
    }
}
