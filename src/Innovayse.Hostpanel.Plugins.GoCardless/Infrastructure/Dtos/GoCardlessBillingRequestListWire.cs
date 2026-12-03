using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>
/// The answer of <c>GET /billing_requests</c>: the billing requests of the page and the cursors for the pages around it.
/// </summary>
/// <param name="BillingRequests">The billing requests of the page.</param>
/// <param name="Meta">The paging information; its <c>after</c> cursor is there when more billing requests exist.</param>
internal sealed record GoCardlessBillingRequestListWire(
    [property: JsonPropertyName(GoCardlessMembers.BillingRequests)] List<GoCardlessBillingRequestWire>? BillingRequests,
    [property: JsonPropertyName(GoCardlessMembers.Meta)] GoCardlessListMetaWire? Meta = null)
{
    /// <summary>Converts the wire list into the plugin's own page.</summary>
    /// <returns>The page; its billing requests are empty when the answer holds none.</returns>
    public GoCardlessBillingRequestPage ToDomain()
    {
        var billingRequests = BillingRequests?.Select(b => b.ToDomain()).ToList() ?? [];
        var after = Meta?.Cursors?.After;
        return new GoCardlessBillingRequestPage(billingRequests, string.IsNullOrEmpty(after) ? null : after);
    }
}
