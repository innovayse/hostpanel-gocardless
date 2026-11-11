using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure;

/// <summary>Builds the JSON bodies this plugin sends to GoCardless. Every body wraps its resource under the resource's plural name, as the API expects.</summary>
internal static class GoCardlessRequests
{
    /// <summary>The metadata member that carries the host's order number on a billing request.</summary>
    private const string OrderNumberMember = "orderNumber";

    /// <summary>The metadata member that carries the host's refund id on a refund.</summary>
    public const string RefundIdMember = "refundId";

    /// <summary>
    /// Builds the create-billing-request body: one payment request, which the payer completes on GoCardless's hosted pages
    /// as an instant bank payment. With the fallback on, a payer whose bank cannot do that is offered a bank debit instead.
    /// </summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="bankDebitFallback">Whether the payer may fall back to a bank debit.</param>
    /// <returns>The JSON body.</returns>
    public static string CreateBillingRequest(PaymentInstruction instruction, GoCardlessCurrency currency, bool bankDebitFallback)
    {
        var billingRequest = new JsonObject
        {
            ["payment_request"] = new JsonObject
            {
                ["amount"] = GoCardlessAmounts.ToWire(instruction.AmountMinor),
                ["currency"] = currency.Alpha,
                ["description"] = string.IsNullOrWhiteSpace(instruction.Description) ? instruction.OrderNumber : instruction.Description,
            },
            ["fallback_enabled"] = bankDebitFallback,
            ["metadata"] = new JsonObject { [OrderNumberMember] = instruction.OrderNumber },
        };
        return new JsonObject { ["billing_requests"] = billingRequest }.ToJsonString();
    }

    /// <summary>
    /// Builds the create-flow body: the hosted page flow of a billing request. The payer is sent back to the host's address
    /// when the flow ends and also when there is no way forward in it, whatever the outcome; the host reads the outcome
    /// from the status, not from the address.
    /// </summary>
    /// <param name="billingRequestId">The billing request id.</param>
    /// <param name="returnUrl">The address the payer is returned to.</param>
    /// <returns>The JSON body.</returns>
    public static string CreateFlow(string billingRequestId, string returnUrl)
    {
        var flow = new JsonObject
        {
            ["redirect_uri"] = returnUrl,
            ["exit_uri"] = returnUrl,
            ["links"] = new JsonObject { ["billing_request"] = billingRequestId },
        };
        return new JsonObject { ["billing_request_flows"] = flow }.ToJsonString();
    }

    /// <summary>Builds the refund body for a payment.</summary>
    /// <param name="paymentId">The payment id.</param>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="totalAmountConfirmation">What the payment will have refunded in total once this refund is made, in minor units.</param>
    /// <param name="hostRefundId">The host's refund id to keep in the metadata.</param>
    /// <returns>The JSON body.</returns>
    public static string Refund(string paymentId, long amountMinor, long totalAmountConfirmation, string hostRefundId)
    {
        var refund = new JsonObject
        {
            ["amount"] = GoCardlessAmounts.ToWire(amountMinor),
            ["total_amount_confirmation"] = GoCardlessAmounts.ToWire(totalAmountConfirmation),
            ["links"] = new JsonObject { ["payment"] = paymentId },
            ["metadata"] = new JsonObject { [RefundIdMember] = hostRefundId },
        };
        return new JsonObject { ["refunds"] = refund }.ToJsonString();
    }
}
