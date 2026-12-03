using Innovayse.Hostpanel.Plugins.GoCardless.Application.Interfaces;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Application;

/// <summary>
/// Finds the billing request (the gateway order id the host knows) a GoCardless payment was created from. A payment
/// event links only the payment, and a payment does not link back to its billing request, so the billing requests of
/// the payment's customer are searched for the one that names the payment. Everything read here is GoCardless's own
/// answer; nothing the webhook sent is trusted beyond the payment id it names.
/// </summary>
internal sealed class GoCardlessPaymentOrders
{
    /// <summary>The most pages of billing requests one search reads, so a delivery can never page without end.</summary>
    private const int MaxSearchPages = 10;

    /// <summary>The GoCardless API client.</summary>
    private readonly IGoCardlessApi _api;

    /// <summary>Initializes the finder.</summary>
    /// <param name="api">The GoCardless API client.</param>
    public GoCardlessPaymentOrders(IGoCardlessApi api)
    {
        _api = api;
    }

    /// <summary>Finds the billing request a payment was created from.</summary>
    /// <param name="paymentId">The payment id the event names.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The billing request id, or <see langword="null"/> when the payment came from no billing request this search finds
    /// (for example a stored charge against a mandate, which the host does not track as an order).
    /// </returns>
    /// <exception cref="ArgumentException"><paramref name="paymentId"/> is blank.</exception>
    public async Task<string?> FindOrderAsync(string paymentId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(paymentId);

        var payment = await _api.GetPaymentAsync(paymentId, ct);
        if (!payment.IsFor(paymentId) || string.IsNullOrEmpty(payment.MandateId))
        {
            return null;
        }

        var mandate = await _api.GetMandateAsync(payment.MandateId, ct);
        if (string.IsNullOrEmpty(mandate.CustomerId))
        {
            return null;
        }

        string? after = null;
        for (var page = 0; page < MaxSearchPages; page++)
        {
            var answer = await _api.ListBillingRequestsAsync(mandate.CustomerId, after, ct);
            var match = answer.BillingRequests.FirstOrDefault(
                b => string.Equals(b.PaymentId, paymentId, StringComparison.Ordinal) && !string.IsNullOrEmpty(b.Id));
            if (match is not null)
            {
                return match.Id;
            }

            if (answer.After is null)
            {
                return null;
            }

            after = answer.After;
        }

        return null;
    }
}
