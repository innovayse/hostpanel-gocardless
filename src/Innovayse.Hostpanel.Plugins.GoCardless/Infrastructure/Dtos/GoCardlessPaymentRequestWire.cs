using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The payment request of a billing request as it is sent on create.</summary>
/// <param name="Amount">The amount in minor units, already checked to fit the 32-bit integer GoCardless takes.</param>
/// <param name="Currency">The alphabetic ISO 4217 currency code, for example <c>EUR</c>.</param>
/// <param name="Description">The description shown to the payer, already cut to its longest length.</param>
internal sealed record GoCardlessPaymentRequestWire(
    [property: JsonPropertyName(GoCardlessMembers.Amount)] int Amount,
    [property: JsonPropertyName(GoCardlessMembers.Currency)] string Currency,
    [property: JsonPropertyName(GoCardlessMembers.Description)] string Description);
