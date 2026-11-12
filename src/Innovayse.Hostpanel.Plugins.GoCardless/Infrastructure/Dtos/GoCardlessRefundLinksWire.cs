using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The links a refund is created with.</summary>
/// <param name="Payment">The id of the payment to refund.</param>
internal sealed record GoCardlessRefundLinksWire(
    [property: JsonPropertyName(GoCardlessMembers.Payment)] string Payment);
