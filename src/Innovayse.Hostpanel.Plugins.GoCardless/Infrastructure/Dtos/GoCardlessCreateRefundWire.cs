using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The body of the create-refund call: the refund under its plural name.</summary>
/// <param name="Refunds">The refund to create.</param>
internal sealed record GoCardlessCreateRefundWire(
    [property: JsonPropertyName(GoCardlessMembers.Refunds)] GoCardlessNewRefundWire Refunds)
{
    /// <summary>Builds the body that refunds a payment.</summary>
    /// <param name="paymentId">The payment id.</param>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="totalAmountConfirmation">
    /// What the payment will have refunded in total once this refund is made, in minor units.
    /// </param>
    /// <param name="hostRefundId">The host's refund id to keep in the metadata.</param>
    /// <returns>The body.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An amount is zero, negative or does not fit.</exception>
    public static GoCardlessCreateRefundWire From(
        string paymentId, long amountMinor, long totalAmountConfirmation, string hostRefundId)
    {
        var refund = new GoCardlessNewRefundWire(
            GoCardlessAmounts.ToWire(amountMinor),
            GoCardlessAmounts.ToWire(totalAmountConfirmation),
            new GoCardlessRefundLinksWire(paymentId),
            new GoCardlessRefundMetadataWire(hostRefundId));
        return new GoCardlessCreateRefundWire(refund);
    }
}
