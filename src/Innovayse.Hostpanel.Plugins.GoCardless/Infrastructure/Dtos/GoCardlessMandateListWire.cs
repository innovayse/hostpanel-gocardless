using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The answer of <c>GET /mandates</c>: the mandates of the page.</summary>
/// <param name="Mandates">The mandates of the page.</param>
internal sealed record GoCardlessMandateListWire(
    [property: JsonPropertyName(GoCardlessMembers.Mandates)] List<GoCardlessMandateWire>? Mandates)
{
    /// <summary>Converts the wire list into the plugin's own mandates.</summary>
    /// <returns>The mandates; empty when the answer holds none.</returns>
    public IReadOnlyList<GoCardlessMandate> ToDomain()
    {
        return Mandates?.Select(m => m.ToDomain()).ToList() ?? [];
    }
}
