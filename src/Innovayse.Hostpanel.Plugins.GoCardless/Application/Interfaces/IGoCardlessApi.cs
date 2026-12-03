using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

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
    /// Whether a payer whose bank cannot do an instant bank payment may pay by bank
    /// debit instead.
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
    /// <param name="prefill">What the hosted page is prefilled with; <see cref="GoCardlessPrefill.None"/> sends
    /// nothing.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The hosted page address, or <see langword="null"/> when GoCardless named none.</returns>
    Task<string?> CreateFlowAsync(
        string billingRequestId, string returnUrl, GoCardlessPrefill prefill, CancellationToken ct);

    /// <summary>
    /// Creates a billing request that only sets up a mandate for a customer, to be completed on the hosted page.
    /// </summary>
    /// <param name="customerId">The customer the mandate is for.</param>
    /// <param name="currency">The currency the mandate takes payments in.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The billing request.</returns>
    Task<GoCardlessBillingRequest> CreateMandateRequestAsync(
        string customerId, GoCardlessCurrency currency, CancellationToken ct);

    /// <summary>
    /// Creates the customer of a client. A repeat under the same idempotency key answers the customer that the first
    /// call created, so asking twice for one client never makes two customers.
    /// </summary>
    /// <param name="clientReference">The host's reference for the client, kept in the customer's metadata.</param>
    /// <param name="email">The client's e-mail address, or <see langword="null"/>; personal data, never logged.</param>
    /// <param name="idempotencyKey">The idempotency key of this customer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The customer id.</returns>
    Task<string> CreateCustomerAsync(
        string clientReference, string? email, string idempotencyKey, CancellationToken ct);

    /// <summary>Reads a customer.</summary>
    /// <param name="customerId">The customer id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The customer.</returns>
    Task<GoCardlessCustomer> GetCustomerAsync(string customerId, CancellationToken ct);

    /// <summary>Records which mandate is the customer's default method, in the customer's metadata.</summary>
    /// <param name="customerId">The customer id.</param>
    /// <param name="mandateId">The mandate to make the default.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the default is recorded.</returns>
    Task SetDefaultMandateAsync(string customerId, string mandateId, CancellationToken ct);

    /// <summary>Reads a mandate.</summary>
    /// <param name="mandateId">The mandate id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The mandate.</returns>
    Task<GoCardlessMandate> GetMandateAsync(string mandateId, CancellationToken ct);

    /// <summary>Lists the mandates of a customer, one page of up to 500, newest first.</summary>
    /// <param name="customerId">The customer id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The mandates of the page.</returns>
    Task<IReadOnlyList<GoCardlessMandate>> ListMandatesAsync(string customerId, CancellationToken ct);

    /// <summary>Lists the bank accounts of a customer, one page of up to 500.</summary>
    /// <param name="customerId">The customer id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The bank accounts of the page.</returns>
    Task<IReadOnlyList<GoCardlessBankAccount>> ListBankAccountsAsync(string customerId, CancellationToken ct);

    /// <summary>Cancels a mandate, and with it the payments against it that can still be cancelled.</summary>
    /// <param name="mandateId">The mandate id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <see langword="true"/> when the mandate is cancelled, <see langword="false"/> when GoCardless says it
    /// cannot be (for example because it is cancelled already).
    /// </returns>
    Task<bool> CancelMandateAsync(string mandateId, CancellationToken ct);

    /// <summary>
    /// Takes a payment against a mandate. A repeat under the same idempotency key answers the payment that the first
    /// call created, so a retry never charges twice.
    /// </summary>
    /// <param name="mandateId">The mandate to charge.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="description">What the payment is for, already cut to its longest length.</param>
    /// <param name="chargeKey">The host's idempotency key, kept in the payment's metadata so the charge can be
    /// found.</param>
    /// <param name="idempotencyKey">The idempotency key of this payment.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The payment, or <see langword="null"/> when GoCardless refused the payment as invalid (HTTP 422),
    /// which is a decline and not a fault.
    /// </returns>
    Task<GoCardlessPayment?> CreateMandatePaymentAsync(
        string mandateId,
        long amountMinor,
        GoCardlessCurrency currency,
        string description,
        string chargeKey,
        string idempotencyKey,
        CancellationToken ct);

    /// <summary>Lists one page of the payments of a customer, newest first.</summary>
    /// <param name="customerId">The customer id.</param>
    /// <param name="after">The cursor of the page to read, or <see langword="null"/> for the first page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page.</returns>
    Task<GoCardlessPaymentPage> ListPaymentsAsync(string customerId, string? after, CancellationToken ct);

    /// <summary>Lists one page of the billing requests of a customer, newest first.</summary>
    /// <param name="customerId">The customer id.</param>
    /// <param name="after">The cursor of the page to read, or <see langword="null"/> for the first page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page.</returns>
    Task<GoCardlessBillingRequestPage> ListBillingRequestsAsync(string customerId, string? after, CancellationToken ct);

    /// <summary>Cancels a billing request that has not been fulfilled.</summary>
    /// <param name="billingRequestId">The billing request id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <see langword="true"/> when it is cancelled, <see langword="false"/> when GoCardless says it can no
    /// longer be.
    /// </returns>
    Task<bool> CancelBillingRequestAsync(string billingRequestId, CancellationToken ct);

    /// <summary>Cancels a payment that has not been submitted to the banks.</summary>
    /// <param name="paymentId">The payment id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <see langword="true"/> when it is cancelled, <see langword="false"/> when GoCardless says it can no
    /// longer be.
    /// </returns>
    Task<bool> CancelPaymentAsync(string paymentId, CancellationToken ct);

    /// <summary>Makes the cheapest authenticated read GoCardless offers, to learn whether the token is
    /// accepted.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How the read ended; a failure of the call is an answer here, never an exception.</returns>
    Task<GoCardlessConnectionState> CheckConnectionAsync(CancellationToken ct);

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
