using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.GoCardless.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Application;

/// <summary>
/// Cancels a payment that has not settled. A billing request nobody has completed is cancelled as a whole; one that is
/// fulfilled is cancelled through its payment, which GoCardless only allows before it is submitted to the banks. Money
/// that is on its way or collected is never touched: a refund is the way back, so those answer not cancellable.
/// </summary>
internal sealed class GoCardlessCancellation
{
    /// <summary>The calls to GoCardless.</summary>
    private readonly IGoCardlessApi _api;

    /// <summary>Initializes the cancellation.</summary>
    /// <param name="api">The calls to GoCardless.</param>
    public GoCardlessCancellation(IGoCardlessApi api)
    {
        _api = api;
    }

    /// <summary>Cancels the payment behind a gateway order id.</summary>
    /// <param name="gatewayOrderId">The billing request id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How the cancellation ended, with the id of what was cancelled when there is one.</returns>
    /// <exception cref="ArgumentException">The order id is blank.</exception>
    /// <exception cref="InvalidOperationException">
    /// An answer is for another billing request or payment, or carries a status this plugin does not know, so the outcome
    /// is not known and nothing is cancelled.
    /// </exception>
    public async Task<PaymentCancelResult> CancelAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);
        var billingRequest = await _api.GetBillingRequestAsync(gatewayOrderId, ct);
        if (!billingRequest.IsFor(gatewayOrderId))
        {
            throw new InvalidOperationException(
                "GoCardless: the answer is not for the billing request that was asked for, so nothing is cancelled.");
        }

        switch (GoCardlessStatusWords.Parse(billingRequest.Status, GoCardlessBillingRequestStatus.Unknown))
        {
            case GoCardlessBillingRequestStatus.Cancelled:
                return new PaymentCancelResult(PaymentCancelOutcome.AlreadyCancelled, gatewayOrderId);
            case GoCardlessBillingRequestStatus.Pending:
            case GoCardlessBillingRequestStatus.ReadyToFulfil:
                return await _api.CancelBillingRequestAsync(gatewayOrderId, ct)
                    ? new PaymentCancelResult(PaymentCancelOutcome.Cancelled, gatewayOrderId)
                    : new PaymentCancelResult(PaymentCancelOutcome.NotCancellable, null);
            case GoCardlessBillingRequestStatus.Fulfilling:
                return new PaymentCancelResult(PaymentCancelOutcome.NotCancellable, null);
            case GoCardlessBillingRequestStatus.Fulfilled:
                return await CancelPaymentOfAsync(billingRequest, ct);
            case GoCardlessBillingRequestStatus.Unknown:
                throw new InvalidOperationException(
                    "GoCardless: the billing request has a status this plugin does not know, so nothing is cancelled.");
            default:
                throw new ArgumentOutOfRangeException(nameof(billingRequest), "Unknown billing request status.");
        }
    }

    /// <summary>Cancels the payment of a fulfilled billing request while GoCardless still lets it.</summary>
    /// <param name="billingRequest">The fulfilled billing request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How the cancellation ended.</returns>
    /// <exception cref="InvalidOperationException">The answer is for another payment or has an unknown status.</exception>
    private async Task<PaymentCancelResult> CancelPaymentOfAsync(
        GoCardlessBillingRequest billingRequest, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(billingRequest.PaymentId))
        {
            return new PaymentCancelResult(PaymentCancelOutcome.NotCancellable, null);
        }

        var paymentId = billingRequest.PaymentId;
        var payment = await _api.GetPaymentAsync(paymentId, ct);
        if (!payment.IsFor(paymentId))
        {
            throw new InvalidOperationException(
                "GoCardless: the answer is not for the payment that was asked for, so nothing is cancelled.");
        }

        switch (GoCardlessStatusWords.Parse(payment.Status, GoCardlessPaymentStatus.Unknown))
        {
            case GoCardlessPaymentStatus.Cancelled:
                return new PaymentCancelResult(PaymentCancelOutcome.AlreadyCancelled, paymentId);
            case GoCardlessPaymentStatus.PendingSubmission:
                return await _api.CancelPaymentAsync(paymentId, ct)
                    ? new PaymentCancelResult(PaymentCancelOutcome.Cancelled, paymentId)
                    : new PaymentCancelResult(PaymentCancelOutcome.NotCancellable, null);
            case GoCardlessPaymentStatus.PendingCustomerApproval:
            case GoCardlessPaymentStatus.Submitted:
            case GoCardlessPaymentStatus.Confirmed:
            case GoCardlessPaymentStatus.PaidOut:
            case GoCardlessPaymentStatus.CustomerApprovalDenied:
            case GoCardlessPaymentStatus.Failed:
            case GoCardlessPaymentStatus.ChargedBack:
                return new PaymentCancelResult(PaymentCancelOutcome.NotCancellable, null);
            case GoCardlessPaymentStatus.Unknown:
                throw new InvalidOperationException(
                    "GoCardless: the payment has a status this plugin does not know, so nothing is cancelled.");
            default:
                throw new ArgumentOutOfRangeException(nameof(payment), "Unknown payment status.");
        }
    }
}
