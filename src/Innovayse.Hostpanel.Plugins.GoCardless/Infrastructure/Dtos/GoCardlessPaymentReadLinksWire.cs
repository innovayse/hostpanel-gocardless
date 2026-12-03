using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The links of a payment as the Payments API returns it; only the mandate is read.</summary>
/// <param name="Mandate">The id of the mandate the payment is taken against, or <see langword="null"/>.</param>
internal sealed record GoCardlessPaymentReadLinksWire(
    [property: JsonPropertyName(GoCardlessMembers.Mandate)] string? Mandate);
