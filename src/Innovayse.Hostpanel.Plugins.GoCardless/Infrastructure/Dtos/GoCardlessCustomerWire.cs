using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>A customer as the Customers API returns it; only what the plugin reads.</summary>
/// <param name="Id">The customer id.</param>
/// <param name="Metadata">
/// The metadata of the customer; the default mandate is under <see cref="GoCardlessMembers.DefaultMandate"/>.
/// </param>
internal sealed record GoCardlessCustomerWire(
    [property: JsonPropertyName(GoCardlessMembers.Id)] string? Id,
    [property: JsonPropertyName(GoCardlessMembers.Metadata)] Dictionary<string, string>? Metadata = null)
{
    /// <summary>Converts the wire customer into the plugin's own customer.</summary>
    /// <returns>The customer.</returns>
    public GoCardlessCustomer ToDomain()
    {
        string? defaultMandate = null;
        Metadata?.TryGetValue(GoCardlessMembers.DefaultMandate, out defaultMandate);
        return new GoCardlessCustomer(Id, defaultMandate);
    }
}
