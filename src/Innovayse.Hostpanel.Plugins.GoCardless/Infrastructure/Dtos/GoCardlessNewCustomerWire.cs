using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>A customer as it is sent on create and on update.</summary>
/// <param name="Email">
/// The customer's e-mail address, or <see langword="null"/> to leave it out; personal data, never logged.
/// </param>
/// <param name="Metadata">The metadata of the customer, free of any personal data.</param>
internal sealed record GoCardlessNewCustomerWire(
    [property: JsonPropertyName(GoCardlessMembers.Email)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Email,
    [property: JsonPropertyName(GoCardlessMembers.Metadata)] Dictionary<string, string> Metadata);
