using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>A mandate as the Mandates API returns it.</summary>
/// <param name="Id">The mandate id.</param>
/// <param name="Status">The mandate status word, for example <c>active</c>.</param>
/// <param name="Links">The resources linked to the mandate.</param>
internal sealed record GoCardlessMandateWire(
    [property: JsonPropertyName(GoCardlessMembers.Id)] string? Id,
    [property: JsonPropertyName(GoCardlessMembers.Status)] string? Status,
    [property: JsonPropertyName(GoCardlessMembers.Links)] GoCardlessMandateLinksWire? Links = null)
{
    /// <summary>Converts the wire mandate into the plugin's own mandate.</summary>
    /// <returns>The mandate.</returns>
    public GoCardlessMandate ToDomain()
    {
        return new GoCardlessMandate(Id, Status, Links?.Customer, Links?.CustomerBankAccount);
    }
}
