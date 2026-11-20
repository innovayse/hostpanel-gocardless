using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The body of the create-payment call: the payment under its plural name.</summary>
/// <param name="Payments">The payment to create.</param>
internal sealed record GoCardlessCreatePaymentWire(
    [property: JsonPropertyName(GoCardlessMembers.Payments)] GoCardlessNewPaymentWire Payments)
{
    /// <summary>Builds the body of a payment taken against a mandate.</summary>
    /// <param name="mandateId">The mandate to charge.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="description">
    /// What the payment is for; cut to <see cref="GoCardlessDescriptions.MaxLength"/> characters.
    /// </param>
    /// <param name="chargeKey">The host's idempotency key of the charge.</param>
    /// <returns>The body.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The amount is zero, negative or does not fit.</exception>
    public static GoCardlessCreatePaymentWire From(
        string mandateId, long amountMinor, GoCardlessCurrency currency, string description, string chargeKey)
    {
        return new GoCardlessCreatePaymentWire(
            new GoCardlessNewPaymentWire(
                GoCardlessAmounts.ToWire(amountMinor),
                currency.Alpha,
                GoCardlessDescriptions.Fit(description),
                new GoCardlessPaymentLinksWire(mandateId),
                new GoCardlessChargeMetadataWire(chargeKey)));
    }
}
