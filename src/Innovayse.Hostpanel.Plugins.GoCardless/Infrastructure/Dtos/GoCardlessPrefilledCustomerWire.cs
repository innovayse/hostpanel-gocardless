using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The customer details a hosted page is prefilled with; only the e-mail address is known.</summary>
/// <param name="Email">The payer's e-mail address; personal data that is sent and never logged.</param>
internal sealed record GoCardlessPrefilledCustomerWire(
    [property: JsonPropertyName(GoCardlessMembers.Email)] string Email);
