using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The links of a webhook event; only the billing request is read.</summary>
/// <param name="BillingRequest">The id of the billing request the event is about, when it is about one.</param>
internal sealed record GoCardlessEventLinksWire(
    [property: JsonPropertyName(GoCardlessMembers.BillingRequest)] string? BillingRequest);
