using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>A payment as the Payments API returns it.</summary>
/// <param name="Id">The payment id.</param>
/// <param name="Status">The payment status word, for example <c>confirmed</c>.</param>
/// <param name="Amount">The amount of the payment in minor units.</param>
/// <param name="AmountRefunded">The amount already refunded in minor units.</param>
/// <param name="Currency">The alphabetic ISO 4217 currency code, for example <c>EUR</c>.</param>
/// <param name="Metadata">
/// The metadata the payment was created with; the host's charge key of a stored charge is under
/// <see cref="GoCardlessMembers.ChargeKey"/>.
/// </param>
/// <param name="Links">The resources the payment links to; only the mandate is read.</param>
internal sealed record GoCardlessPaymentWire(
    [property: JsonPropertyName(GoCardlessMembers.Id)] string? Id,
    [property: JsonPropertyName(GoCardlessMembers.Status)] string? Status,
    [property: JsonPropertyName(GoCardlessMembers.Amount)] long? Amount = null,
    [property: JsonPropertyName(GoCardlessMembers.AmountRefunded)] long? AmountRefunded = null,
    [property: JsonPropertyName(GoCardlessMembers.Currency)] string? Currency = null,
    [property: JsonPropertyName(GoCardlessMembers.Metadata)] Dictionary<string, string>? Metadata = null,
    [property: JsonPropertyName(GoCardlessMembers.Links)] GoCardlessPaymentReadLinksWire? Links = null)
{
    /// <summary>Converts the wire payment into the plugin's own payment.</summary>
    /// <returns>The payment.</returns>
    public GoCardlessPayment ToDomain()
    {
        string? chargeKey = null;
        Metadata?.TryGetValue(GoCardlessMembers.ChargeKey, out chargeKey);
        return new GoCardlessPayment(Id, Status, Amount, AmountRefunded, Currency, chargeKey, Links?.Mandate);
    }
}
