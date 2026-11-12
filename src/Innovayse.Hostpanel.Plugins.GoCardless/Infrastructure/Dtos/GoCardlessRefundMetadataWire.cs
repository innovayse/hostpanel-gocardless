using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The metadata a refund is created with.</summary>
/// <param name="RefundId">The host's refund id, which lets a retry find the refund.</param>
internal sealed record GoCardlessRefundMetadataWire(
    [property: JsonPropertyName(GoCardlessMembers.RefundId)] string RefundId);
