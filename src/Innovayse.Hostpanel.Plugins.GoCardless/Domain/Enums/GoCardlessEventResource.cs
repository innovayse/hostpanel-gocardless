namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

/// <summary>
/// The kind of resource a GoCardless webhook event is about, as far as this plugin acts on it. Read with
/// <see cref="GoCardlessStatusWords.Parse(string, GoCardlessEventResource)"/>. Values start at 1.
/// </summary>
internal enum GoCardlessEventResource
{
    /// <summary>A resource this plugin does not act on; the event is acknowledged and nothing else.</summary>
    Unknown = 1,

    /// <summary>A billing request, whose id is the gateway order id of this plugin.</summary>
    BillingRequests = 2,

    /// <summary>A payment; its events link only the payment, not the billing request it was created from.</summary>
    Payments = 3,
}
