using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>
/// One event of a GoCardless webhook delivery, as the plugin understands it. An event is only a hint that an order
/// probably changed: it never settles anything, the host reads the order from GoCardless itself.
/// </summary>
/// <param name="Resource">The kind of resource the event is about.</param>
/// <param name="Action">What happened to it.</param>
/// <param name="BillingRequestId">The id of the billing request the event links to, or <see langword="null"/>.</param>
internal sealed record GoCardlessWebhookEvent(
    GoCardlessEventResource Resource, GoCardlessEventAction Action, string? BillingRequestId)
{
    /// <summary>
    /// Gets the gateway order id the host should read because of this event: the billing request of an event that
    /// ends it. It is <see langword="null"/> for every other event, which is acknowledged and not acted on.
    /// </summary>
    public string? OrderToRead =>
        Resource == GoCardlessEventResource.BillingRequests
        && Action is GoCardlessEventAction.Fulfilled or GoCardlessEventAction.Cancelled or GoCardlessEventAction.Failed
        && !string.IsNullOrWhiteSpace(BillingRequestId)
            ? BillingRequestId
            : null;
}
