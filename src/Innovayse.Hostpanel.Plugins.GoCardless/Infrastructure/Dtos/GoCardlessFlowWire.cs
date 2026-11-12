using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>A billing request flow as the Billing Request Flows API returns it on create.</summary>
/// <param name="AuthorisationUrl">The hosted page address the payer is sent to.</param>
internal sealed record GoCardlessFlowWire(
    [property: JsonPropertyName(GoCardlessMembers.AuthorisationUrl)] string? AuthorisationUrl);
