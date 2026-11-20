using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The links of a mandate; only the customer and the bank account are read.</summary>
/// <param name="Customer">The id of the customer the mandate belongs to.</param>
/// <param name="CustomerBankAccount">The id of the bank account the mandate debits.</param>
internal sealed record GoCardlessMandateLinksWire(
    [property: JsonPropertyName(GoCardlessMembers.Customer)] string? Customer,
    [property: JsonPropertyName(GoCardlessMembers.CustomerBankAccount)] string? CustomerBankAccount);
