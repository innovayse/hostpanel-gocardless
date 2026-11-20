using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>A billing request flow as it is sent on create.</summary>
/// <param name="RedirectUri">The address the payer is sent back to when the flow ends.</param>
/// <param name="ExitUri">The address the payer is sent to when there is no way forward in the flow.</param>
/// <param name="Links">The billing request the flow belongs to.</param>
/// <param name="Language">The ISO 639-1 language of the hosted page, or <see langword="null"/> to leave it out.</param>
/// <param name="PrefilledCustomer">The customer details the page is prefilled with, or <see langword="null"/>.</param>
internal sealed record GoCardlessNewFlowWire(
    [property: JsonPropertyName(GoCardlessMembers.RedirectUri)] string RedirectUri,
    [property: JsonPropertyName(GoCardlessMembers.ExitUri)] string ExitUri,
    [property: JsonPropertyName(GoCardlessMembers.Links)] GoCardlessFlowLinksWire Links,
    [property: JsonPropertyName(GoCardlessMembers.Language)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Language = null,
    [property: JsonPropertyName(GoCardlessMembers.PrefilledCustomer)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    GoCardlessPrefilledCustomerWire? PrefilledCustomer = null);
