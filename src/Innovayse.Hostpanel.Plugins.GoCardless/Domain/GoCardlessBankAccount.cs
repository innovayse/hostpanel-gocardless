namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>A customer bank account as the plugin understands it; only what a payer needs to recognise it.</summary>
/// <param name="Id">The customer bank account id, beginning with <c>BA</c>.</param>
/// <param name="BankName">The name of the bank, or <see langword="null"/> when GoCardless does not know it.</param>
/// <param name="AccountNumberEnding">
/// The last digits of the account number, or <see langword="null"/> when GoCardless gives none.
/// </param>
internal sealed record GoCardlessBankAccount(string? Id, string? BankName, string? AccountNumberEnding);
