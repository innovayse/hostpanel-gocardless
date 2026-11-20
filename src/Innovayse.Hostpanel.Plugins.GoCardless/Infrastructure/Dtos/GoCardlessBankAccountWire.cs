using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>A customer bank account as the Customer Bank Accounts API returns it; only what the plugin shows.</summary>
/// <param name="Id">The bank account id.</param>
/// <param name="BankName">The name of the bank.</param>
/// <param name="AccountNumberEnding">The last digits of the account number.</param>
internal sealed record GoCardlessBankAccountWire(
    [property: JsonPropertyName(GoCardlessMembers.Id)] string? Id,
    [property: JsonPropertyName(GoCardlessMembers.BankName)] string? BankName = null,
    [property: JsonPropertyName(GoCardlessMembers.AccountNumberEnding)] string? AccountNumberEnding = null)
{
    /// <summary>Converts the wire bank account into the plugin's own bank account.</summary>
    /// <returns>The bank account.</returns>
    public GoCardlessBankAccount ToDomain()
    {
        return new GoCardlessBankAccount(Id, BankName, AccountNumberEnding);
    }
}
