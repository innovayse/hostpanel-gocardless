using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>A refund as it is sent on create.</summary>
/// <param name="Amount">The amount to refund in minor units, already checked to fit the 32-bit integer.</param>
/// <param name="TotalAmountConfirmation">
/// What the payment will have refunded in total once this refund is made, in minor units.
/// </param>
/// <param name="Links">The payment to refund.</param>
/// <param name="Metadata">The metadata that carries the host's refund id.</param>
internal sealed record GoCardlessNewRefundWire(
    [property: JsonPropertyName(GoCardlessMembers.Amount)] int Amount,
    [property: JsonPropertyName(GoCardlessMembers.TotalAmountConfirmation)] int TotalAmountConfirmation,
    [property: JsonPropertyName(GoCardlessMembers.Links)] GoCardlessRefundLinksWire Links,
    [property: JsonPropertyName(GoCardlessMembers.Metadata)] GoCardlessRefundMetadataWire Metadata);
