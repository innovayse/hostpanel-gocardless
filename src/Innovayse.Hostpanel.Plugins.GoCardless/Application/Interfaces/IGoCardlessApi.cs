using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Application.Interfaces;

/// <summary>
/// The calls this plugin makes to GoCardless. The application layer depends on this port, never on the HTTP client.
/// </summary>
internal interface IGoCardlessApi
{
    /// <summary>
    /// Creates a billing request for one payment. A repeat under the same idempotency key answers the billing request
    /// that the first call created, so a retry never creates a second one.
    /// </summary>
    /// <param name="instruction">The payment to start.</param>
    /// <param name="currency">The currency to charge in.</param>
    /// <param name="bankDebitFallback">
    /// Whether a payer whose bank cannot do an instant bank payment may pay by bank debit instead.
    /// </param>
    /// <param name="idempotencyKey">The idempotency key of this billing request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The billing request.</returns>
    Task<GoCardlessBillingRequest> CreateBillingRequestAsync(
        PaymentInstruction instruction,
        GoCardlessCurrency currency,
        bool bankDebitFallback,
        string idempotencyKey,
        CancellationToken ct);

    /// <summary>
    /// Creates the hosted page flow of a billing request. GoCardless answers with the address to send the payer to.
    /// </summary>
    /// <param name="billingRequestId">The billing request id.</param>
    /// <param name="returnUrl">The address the payer is returned to when the flow ends, whatever the outcome.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The hosted page address, or <see langword="null"/> when GoCardless named none.</returns>
    Task<string?> CreateFlowAsync(string billingRequestId, string returnUrl, CancellationToken ct);

    /// <summary>Reads a billing request.</summary>
    /// <param name="billingRequestId">The billing request id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The billing request.</returns>
    Task<GoCardlessBillingRequest> GetBillingRequestAsync(string billingRequestId, CancellationToken ct);

    /// <summary>Reads a payment.</summary>
    /// <param name="paymentId">The payment id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The payment.</returns>
    Task<GoCardlessPayment> GetPaymentAsync(string paymentId, CancellationToken ct);

    /// <summary>
    /// Refunds a payment, fully or partly. A repeat under the same idempotency key answers the refund that the first
    /// call created, so a retry never creates a second one.
    /// </summary>
    /// <param name="paymentId">The payment id.</param>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="totalAmountConfirmation">
    /// What the payment will have refunded in total once this refund is made, in minor units. GoCardless refuses the
    /// refund when it does not match what it has refunded plus this amount, so two refunds made without knowledge of
    /// each other cannot both go through.
    /// </param>
    /// <param name="hostRefundId">
    /// The host's refund id, stored in the metadata of the refund so a retry can find it.
    /// </param>
    /// <param name="idempotencyKey">The idempotency key of this refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refund.</returns>
    Task<GoCardlessRefund> CreateRefundAsync(
        string paymentId,
        long amountMinor,
        long totalAmountConfirmation,
        string hostRefundId,
        string idempotencyKey,
        CancellationToken ct);

    /// <summary>Lists the refunds of a payment, one page.</summary>
    /// <param name="paymentId">The payment id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The first page of refunds, which says whether more exist.</returns>
    Task<GoCardlessRefundPage> ListRefundsAsync(string paymentId, CancellationToken ct);
}
