using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>A billing request flow as it is sent on create.</summary>
/// <param name="RedirectUri">The address the payer is sent back to when the flow ends.</param>
/// <param name="ExitUri">The address the payer is sent to when there is no way forward in the flow.</param>
/// <param name="Links">The billing request the flow belongs to.</param>
internal sealed record GoCardlessNewFlowWire(
    [property: JsonPropertyName(GoCardlessMembers.RedirectUri)] string RedirectUri,
    [property: JsonPropertyName(GoCardlessMembers.ExitUri)] string ExitUri,
    [property: JsonPropertyName(GoCardlessMembers.Links)] GoCardlessFlowLinksWire Links);
