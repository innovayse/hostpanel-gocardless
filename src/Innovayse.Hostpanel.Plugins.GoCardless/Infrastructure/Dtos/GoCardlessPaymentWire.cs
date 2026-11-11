using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>A payment as the Payments API returns it.</summary>
/// <param name="Id">The payment id.</param>
/// <param name="Status">The payment status word, for example <c>confirmed</c>.</param>
/// <param name="Amount">The amount of the payment in minor units.</param>
/// <param name="AmountRefunded">The amount already refunded in minor units.</param>
/// <param name="Currency">The alphabetic ISO 4217 currency code, for example <c>EUR</c>.</param>
internal sealed record GoCardlessPaymentWire(
    [property: JsonPropertyName(GoCardlessMembers.Id)] string? Id,
    [property: JsonPropertyName(GoCardlessMembers.Status)] string? Status,
    [property: JsonPropertyName(GoCardlessMembers.Amount)] long? Amount = null,
    [property: JsonPropertyName(GoCardlessMembers.AmountRefunded)] long? AmountRefunded = null,
    [property: JsonPropertyName(GoCardlessMembers.Currency)] string? Currency = null)
{
    /// <summary>Converts the wire payment into the plugin's own payment.</summary>
    /// <returns>The payment.</returns>
    public GoCardlessPayment ToDomain()
    {
        return new GoCardlessPayment(Id, Status, Amount, AmountRefunded, Currency);
    }
}
