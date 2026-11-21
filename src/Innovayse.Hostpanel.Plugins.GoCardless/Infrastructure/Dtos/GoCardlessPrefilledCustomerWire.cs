using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>
/// The customer details a hosted page is prefilled with. Every member is optional and a member that is not known is
/// left out of the body.
/// </summary>
/// <param name="Email">The payer's e-mail address; personal data that is sent and never logged.</param>
/// <param name="GivenName">The payer's first name; personal data that is sent and never logged.</param>
/// <param name="FamilyName">The payer's surname; personal data that is sent and never logged.</param>
/// <param name="CountryCode">The two-letter country code of the payer.</param>
/// <param name="PhoneNumber">The payer's phone number; personal data that is sent and never logged.</param>
internal sealed record GoCardlessPrefilledCustomerWire(
    [property: JsonPropertyName(GoCardlessMembers.Email)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Email,
    [property: JsonPropertyName(GoCardlessMembers.GivenName)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? GivenName,
    [property: JsonPropertyName(GoCardlessMembers.FamilyName)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? FamilyName,
    [property: JsonPropertyName(GoCardlessMembers.CountryCode)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? CountryCode,
    [property: JsonPropertyName(GoCardlessMembers.PhoneNumber)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? PhoneNumber)
{
    /// <summary>Builds the customer details of a prefill.</summary>
    /// <param name="prefill">The prefill; its customer members are copied and the language is not part of them.</param>
    /// <returns>The customer details.</returns>
    public static GoCardlessPrefilledCustomerWire From(GoCardlessPrefill prefill)
    {
        return new GoCardlessPrefilledCustomerWire(
            prefill.Email, prefill.GivenName, prefill.FamilyName, prefill.CountryCode, prefill.PhoneNumber);
    }
}
