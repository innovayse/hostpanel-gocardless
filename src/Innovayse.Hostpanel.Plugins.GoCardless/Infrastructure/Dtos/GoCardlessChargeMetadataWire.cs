using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The metadata a payment against a mandate is created with.</summary>
/// <param name="ChargeKey">The host's idempotency key of the charge, which lets the charge be found again.</param>
internal sealed record GoCardlessChargeMetadataWire(
    [property: JsonPropertyName(GoCardlessMembers.ChargeKey)] string ChargeKey);
