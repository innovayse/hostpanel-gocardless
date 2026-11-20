using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>
/// The answer of <c>GET /payments</c>: the payments of the page and the cursors for the pages around it.
/// </summary>
/// <param name="Payments">The payments of the page.</param>
/// <param name="Meta">The paging information; its <c>after</c> cursor is there when more payments exist.</param>
internal sealed record GoCardlessPaymentListWire(
    [property: JsonPropertyName(GoCardlessMembers.Payments)] List<GoCardlessPaymentWire>? Payments,
    [property: JsonPropertyName(GoCardlessMembers.Meta)] GoCardlessListMetaWire? Meta = null)
{
    /// <summary>Converts the wire list into the plugin's own page.</summary>
    /// <returns>The page; its payments are empty when the answer holds none.</returns>
    public GoCardlessPaymentPage ToDomain()
    {
        var payments = Payments?.Select(p => p.ToDomain()).ToList() ?? [];
        var after = Meta?.Cursors?.After;
        return new GoCardlessPaymentPage(payments, string.IsNullOrEmpty(after) ? null : after);
    }
}
