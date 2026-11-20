using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>A billing request as the Billing Requests API returns it (create and show).</summary>
/// <param name="Id">The billing request id; the gateway order id of this plugin.</param>
/// <param name="Status">The billing request status word, for example <c>fulfilled</c>.</param>
/// <param name="Links">The resources linked to the billing request, including the payment once it exists.</param>
internal sealed record GoCardlessBillingRequestWire(
    [property: JsonPropertyName(GoCardlessMembers.Id)] string? Id,
    [property: JsonPropertyName(GoCardlessMembers.Status)] string? Status,
    [property: JsonPropertyName(GoCardlessMembers.Links)] GoCardlessBillingRequestLinksWire? Links = null)
{
    /// <summary>Converts the wire billing request into the plugin's own billing request.</summary>
    /// <returns>The billing request.</returns>
    public GoCardlessBillingRequest ToDomain()
    {
        return new GoCardlessBillingRequest(Id, Status, Links?.PaymentRequestPayment, Links?.MandateRequestMandate);
    }
}
