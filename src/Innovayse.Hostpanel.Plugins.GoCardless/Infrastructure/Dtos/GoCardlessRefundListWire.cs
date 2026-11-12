using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>
/// The answer of <c>GET /refunds</c>: the refunds of the page and the cursors for the pages around it.
/// </summary>
/// <param name="Refunds">The refunds of the page.</param>
/// <param name="Meta">The paging information; its <c>after</c> cursor is there when more refunds exist.</param>
internal sealed record GoCardlessRefundListWire(
    [property: JsonPropertyName(GoCardlessMembers.Refunds)] List<GoCardlessRefundWire>? Refunds,
    [property: JsonPropertyName(GoCardlessMembers.Meta)] GoCardlessListMetaWire? Meta = null)
{
    /// <summary>Converts the wire list into the plugin's own page.</summary>
    /// <returns>The page; its refunds are empty when the answer holds none.</returns>
    public GoCardlessRefundPage ToDomain()
    {
        var refunds = Refunds?.Select(r => r.ToDomain()).ToList() ?? [];
        return new GoCardlessRefundPage(refunds, !string.IsNullOrEmpty(Meta?.Cursors?.After));
    }
}
