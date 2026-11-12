using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The links a billing request flow is created with.</summary>
/// <param name="BillingRequest">The id of the billing request the flow belongs to.</param>
internal sealed record GoCardlessFlowLinksWire(
    [property: JsonPropertyName(GoCardlessMembers.BillingRequest)] string BillingRequest);
