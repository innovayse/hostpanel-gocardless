using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The links a billing request is created with.</summary>
/// <param name="Customer">The id of the customer the billing request is made for.</param>
internal sealed record GoCardlessBillingRequestCustomerLinksWire(
    [property: JsonPropertyName(GoCardlessMembers.Customer)] string Customer);
