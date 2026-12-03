using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>
/// One event of a GoCardless webhook delivery, as the plugin understands it. An event is only a hint that an order
/// probably changed: it never settles or reverses anything, the host reads the order from GoCardless itself.
/// </summary>
/// <param name="Resource">The kind of resource the event is about.</param>
/// <param name="Action">What happened to it.</param>
/// <param name="BillingRequestId">The id of the billing request the event links to, or <see langword="null"/>.</param>
/// <param name="PaymentId">The id of the payment the event links to, or <see langword="null"/>.</param>
internal sealed record GoCardlessWebhookEvent(
    GoCardlessEventResource Resource, GoCardlessEventAction Action, string? BillingRequestId, string? PaymentId = null)
{
    /// <summary>
    /// Gets the gateway order id the host should read because of this event: the billing request of an event that
    /// ends it. It is <see langword="null"/> for every other event.
    /// </summary>
    public string? OrderToRead =>
        Resource == GoCardlessEventResource.BillingRequests
        && Action is GoCardlessEventAction.Fulfilled or GoCardlessEventAction.Cancelled or GoCardlessEventAction.Failed
        && !string.IsNullOrWhiteSpace(BillingRequestId)
            ? BillingRequestId
            : null;

    /// <summary>
    /// Gets the payment whose money may have been taken back: the payment of a <c>failed</c> or <c>charged_back</c>
    /// payment event, which GoCardless also sends after a payment was confirmed (a late failure, a Direct Debit Guarantee
    /// claim). The event links only the payment, so the billing request (the order id) is looked up before the host is
    /// asked to read it. It is <see langword="null"/> for every other event.
    /// </summary>
    public string? PaymentToCheck =>
        Resource == GoCardlessEventResource.Payments
        && Action is GoCardlessEventAction.Failed or GoCardlessEventAction.ChargedBack
        && !string.IsNullOrWhiteSpace(PaymentId)
            ? PaymentId
            : null;
}
