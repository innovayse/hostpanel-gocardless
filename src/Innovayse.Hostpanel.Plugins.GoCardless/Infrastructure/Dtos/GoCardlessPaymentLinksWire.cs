using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The links a payment against a mandate is created with.</summary>
/// <param name="Mandate">The id of the mandate the payment is taken against.</param>
internal sealed record GoCardlessPaymentLinksWire(
    [property: JsonPropertyName(GoCardlessMembers.Mandate)] string Mandate);
