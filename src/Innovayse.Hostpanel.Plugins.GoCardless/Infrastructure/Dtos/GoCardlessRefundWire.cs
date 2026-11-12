using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>A refund as the Refunds API returns it.</summary>
/// <param name="Id">The refund id.</param>
/// <param name="Status">The refund status word, for example <c>created</c>.</param>
/// <param name="Metadata">
/// The metadata the refund was created with; the host's refund id is under <see cref="GoCardlessMembers.RefundId"/>.
/// </param>
internal sealed record GoCardlessRefundWire(
    [property: JsonPropertyName(GoCardlessMembers.Id)] string? Id,
    [property: JsonPropertyName(GoCardlessMembers.Status)] string? Status,
    [property: JsonPropertyName(GoCardlessMembers.Metadata)] Dictionary<string, string>? Metadata = null)
{
    /// <summary>Converts the wire refund into the plugin's own refund.</summary>
    /// <returns>The refund.</returns>
    public GoCardlessRefund ToDomain()
    {
        string? hostRefundId = null;
        Metadata?.TryGetValue(GoCardlessMembers.RefundId, out hostRefundId);
        return new GoCardlessRefund(Id, Status, hostRefundId);
    }
}
