using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Application;

/// <summary>Turns a GoCardless payment into the status the host understands.</summary>
internal static class GoCardlessPaymentStatusMapper
{
    /// <summary>
    /// Maps a payment. A bank debit settles days after it is created, so the plugin reports a payment as paid only when
    /// GoCardless says <c>confirmed</c> (collected) or <c>paid_out</c> (included in a payout), and only when the answer
    /// checks out: it is the payment that was asked for, its currency is one the plugin knows and its amount is a known
    /// positive number. Otherwise the payment is pending, which credits nothing, so a half-readable answer never pays
    /// an invoice. <c>pending_customer_approval</c>, <c>pending_submission</c>, <c>submitted</c> and any status this
    /// plugin does not know are pending. <c>cancelled</c> and <c>customer_approval_denied</c> are declined.
    /// <c>failed</c> and <c>charged_back</c> are reversed, because GoCardless reaches them also after a payment was
    /// confirmed (a late failure, a Direct Debit Guarantee claim): a host that recorded the payment reverses it and
    /// reopens the invoice, and to one that did not it is simply not paid. They are logged as a warning.
    /// </summary>
    /// <param name="payment">The payment as GoCardless reports it.</param>
    /// <param name="requestedId">The payment id the billing request names.</param>
    /// <param name="logger">
    /// Logger for the warnings written when an answer does not check out or a payment is lost.
    /// </param>
    /// <returns>
    /// The mapped status, with the payment id as transaction id and the amount and currency when paid.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The parsed status is not a defined member.</exception>
    public static GatewayPaymentStatus Map(GoCardlessPayment payment, string requestedId, ILogger logger)
    {
        var status = GoCardlessStatusWords.Parse(payment.Status, GoCardlessPaymentStatus.Unknown);
        if (!payment.IsFor(requestedId))
        {
            logger.LogWarning(
                "GoCardless payment {PaymentId} was asked for but the answer is for another payment, "
                + "so it is reported as pending",
                requestedId);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, payment.Status);
        }

        switch (status)
        {
            case GoCardlessPaymentStatus.Confirmed:
            case GoCardlessPaymentStatus.PaidOut:
                return MapSettled(payment, requestedId, status, logger);
            case GoCardlessPaymentStatus.Failed:
            case GoCardlessPaymentStatus.ChargedBack:
                // A bank debit can fail late or be charged back after it was confirmed, so the money is taken back. The
                // host reverses a payment it recorded only on this answer; one it never recorded stays unpaid.
                logger.LogWarning(
                    "GoCardless payment {PaymentId} is now {Status}, so it is reported as reversed",
                    requestedId,
                    status);
                return new GatewayPaymentStatus(GatewayPaymentState.Reversed, null, payment.Status);
            case GoCardlessPaymentStatus.Cancelled:
            case GoCardlessPaymentStatus.CustomerApprovalDenied:
                return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, payment.Status);
            case GoCardlessPaymentStatus.Unknown:
            case GoCardlessPaymentStatus.PendingCustomerApproval:
            case GoCardlessPaymentStatus.PendingSubmission:
            case GoCardlessPaymentStatus.Submitted:
                return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, payment.Status);
            default:
                throw new ArgumentOutOfRangeException(nameof(payment), "Unknown payment status.");
        }
    }

    /// <summary>
    /// Maps a payment GoCardless calls confirmed or paid out, failing closed when its amount or currency is not good.
    /// </summary>
    /// <param name="payment">The payment as GoCardless reports it, already known to be the one asked for.</param>
    /// <param name="requestedId">The payment id the billing request names, for the log.</param>
    /// <param name="status">The parsed status, for the log.</param>
    /// <param name="logger">Logger for the warning.</param>
    /// <returns>Paid when the currency and amount are both good, otherwise pending.</returns>
    private static GatewayPaymentStatus MapSettled(
        GoCardlessPayment payment, string requestedId, GoCardlessPaymentStatus status, ILogger logger)
    {
        var currency = GoCardlessCurrencies.FromAlpha(payment.CurrencyCode);
        var amountMinor = GoCardlessAmounts.ReadPositive(payment.Amount);
        if (currency is null || amountMinor is null)
        {
            logger.LogWarning(
                "GoCardless payment {PaymentId} reads {Status} but its currency or amount does not check out, "
                + "so it is reported as pending",
                requestedId,
                status);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, payment.Status);
        }

        return new GatewayPaymentStatus(
            GatewayPaymentState.Paid, payment.Id, payment.Status, amountMinor, currency.Numeric);
    }
}
