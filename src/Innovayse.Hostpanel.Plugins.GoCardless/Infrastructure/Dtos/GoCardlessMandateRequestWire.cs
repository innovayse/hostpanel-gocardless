using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>
/// The mandate request of a billing request as it is sent on create. No scheme is named: the payer's bank decides which
/// scheme the mandate is set up under.
/// </summary>
/// <param name="Currency">The alphabetic ISO 4217 currency code the mandate takes payments in, for example <c>EUR</c>.</param>
internal sealed record GoCardlessMandateRequestWire(
    [property: JsonPropertyName(GoCardlessMembers.Currency)] string Currency);
