using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The answer of <c>GET /customer_bank_accounts</c>: the bank accounts of the page.</summary>
/// <param name="CustomerBankAccounts">The bank accounts of the page.</param>
internal sealed record GoCardlessBankAccountListWire(
    [property: JsonPropertyName(GoCardlessMembers.CustomerBankAccounts)]
    List<GoCardlessBankAccountWire>? CustomerBankAccounts)
{
    /// <summary>Converts the wire list into the plugin's own bank accounts.</summary>
    /// <returns>The bank accounts; empty when the answer holds none.</returns>
    public IReadOnlyList<GoCardlessBankAccount> ToDomain()
    {
        return CustomerBankAccounts?.Select(a => a.ToDomain()).ToList() ?? [];
    }
}
