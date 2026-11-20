using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>A payment against a mandate as it is sent on create.</summary>
/// <param name="Amount">The amount in minor units, already checked to fit the 32-bit integer GoCardless takes.</param>
/// <param name="Currency">The alphabetic ISO 4217 currency code, for example <c>EUR</c>.</param>
/// <param name="Description">What the payment is for, already cut to its longest length.</param>
/// <param name="Links">The mandate the payment is taken against.</param>
/// <param name="Metadata">The metadata that lets the charge be found again.</param>
internal sealed record GoCardlessNewPaymentWire(
    [property: JsonPropertyName(GoCardlessMembers.Amount)] int Amount,
    [property: JsonPropertyName(GoCardlessMembers.Currency)] string Currency,
    [property: JsonPropertyName(GoCardlessMembers.Description)] string Description,
    [property: JsonPropertyName(GoCardlessMembers.Links)] GoCardlessPaymentLinksWire Links,
    [property: JsonPropertyName(GoCardlessMembers.Metadata)] GoCardlessChargeMetadataWire Metadata);
