using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.GoCardless.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Application;

/// <summary>
/// The stored methods of a customer, which at GoCardless are Direct Debit mandates: finding the customer of a client,
/// reading what a finished save session stored, listing, choosing the default and removing. The mandate id is the
/// method reference. A mandate is only ever touched for the customer it belongs to, so a method reference of one client
/// can never act on another's.
/// </summary>
internal sealed class GoCardlessStoredMethods
{
    /// <summary>The calls to GoCardless.</summary>
    private readonly IGoCardlessApi _api;

    /// <summary>Initializes the stored methods.</summary>
    /// <param name="api">The calls to GoCardless.</param>
    public GoCardlessStoredMethods(IGoCardlessApi api)
    {
        _api = api;
    }

    /// <summary>
    /// Gets the answer for a session that stored nothing: abandoned, still open, unknown or not completed by the payer.
    /// </summary>
    public static SavedMethodResult NothingSaved { get; } = new(false, null);

    /// <summary>Finds or creates the GoCardless customer of a client.</summary>
    /// <param name="context">The host's client reference and contact details.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The customer reference, which is the GoCardless customer id.</returns>
    /// <exception cref="ArgumentException">The client reference is blank.</exception>
    public async Task<CredentialCustomerResult> EnsureCustomerAsync(
        CredentialCustomerContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        var key = GoCardlessRequestIds.ForCustomer(context.ClientReference);
        var id = await _api.CreateCustomerAsync(context.ClientReference, context.Email, key, ct);
        return new CredentialCustomerResult(id);
    }

    /// <summary>
    /// Reads what a save session stored. The session is the billing request that asked for the mandate, so the answer
    /// follows from GoCardless's own state and asking again gives the same answer.
    /// </summary>
    /// <param name="sessionId">The billing request id of the session.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The stored method when the billing request is fulfilled and its mandate can be charged, otherwise a result that
    /// says nothing was saved.
    /// </returns>
    /// <exception cref="InvalidOperationException">An answer is for another billing request or mandate.</exception>
    public async Task<SavedMethodResult> CompleteAsync(string sessionId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        var billingRequest = await _api.GetBillingRequestAsync(sessionId, ct);
        if (!billingRequest.IsFor(sessionId))
        {
            throw new InvalidOperationException(
                "GoCardless: the answer is not for the billing request that was asked for.");
        }

        var status = GoCardlessStatusWords.Parse(billingRequest.Status, GoCardlessBillingRequestStatus.Unknown);
        if (status != GoCardlessBillingRequestStatus.Fulfilled || string.IsNullOrEmpty(billingRequest.MandateId))
        {
            return NothingSaved;
        }

        var method = await ReadMethodAsync(billingRequest.MandateId, ct);
        return method is null ? NothingSaved : new SavedMethodResult(true, method);
    }

    /// <summary>Reads one mandate as a stored method.</summary>
    /// <param name="mandateId">The mandate id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The method, or <see langword="null"/> when the mandate cannot be charged or has no customer.</returns>
    /// <exception cref="InvalidOperationException">The answer is for another mandate.</exception>
    public async Task<SavedMethod?> ReadMethodAsync(string mandateId, CancellationToken ct)
    {
        var mandate = await _api.GetMandateAsync(mandateId, ct);
        if (!mandate.IsFor(mandateId))
        {
            throw new InvalidOperationException("GoCardless: the answer is not for the mandate that was asked for.");
        }

        if (!mandate.IsUsable || string.IsNullOrEmpty(mandate.CustomerId))
        {
            return null;
        }

        var accounts = await _api.ListBankAccountsAsync(mandate.CustomerId, ct);
        return ToMethod(mandateId, mandate, accounts, false);
    }

    /// <summary>
    /// Lists the methods of a customer: the mandates that can be charged, with the bank name and last digits of the
    /// account they debit. The default is the mandate the host chose, or the newest one when none was chosen or the
    /// chosen one is gone.
    /// </summary>
    /// <param name="customerRef">The GoCardless customer id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The methods, newest first; empty when the customer has none.</returns>
    public async Task<IReadOnlyList<SavedMethod>> ListAsync(string customerRef, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customerRef);
        var usable = new List<(string Id, GoCardlessMandate Mandate)>();
        foreach (var mandate in await _api.ListMandatesAsync(customerRef, ct))
        {
            if (mandate.Id is { Length: > 0 } id && mandate.IsUsable && mandate.BelongsTo(customerRef))
            {
                usable.Add((id, mandate));
            }
        }

        if (usable.Count == 0)
        {
            return [];
        }

        var accounts = await _api.ListBankAccountsAsync(customerRef, ct);
        var customer = await _api.GetCustomerAsync(customerRef, ct);
        var chosen = usable.Any(m => m.Id == customer.DefaultMandateId) ? customer.DefaultMandateId : usable[0].Id;
        return usable.Select(m => ToMethod(m.Id, m.Mandate, accounts, m.Id == chosen)).ToList();
    }

    /// <summary>Makes a mandate the default method of its customer.</summary>
    /// <param name="customerRef">The GoCardless customer id.</param>
    /// <param name="methodRef">The mandate id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the default is recorded.</returns>
    /// <exception cref="InvalidOperationException">
    /// The mandate is not the customer's or cannot be charged, so it is never made the default.
    /// </exception>
    public async Task SetDefaultAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        var mandate = await ReadOwnedMandateAsync(customerRef, methodRef, ct);
        if (!mandate.IsUsable)
        {
            throw new InvalidOperationException(
                "GoCardless: the mandate cannot be charged, so it is not made the default.");
        }

        await _api.SetDefaultMandateAsync(customerRef, methodRef, ct);
    }

    /// <summary>
    /// Cancels a mandate. A mandate that can no longer be charged is already gone from the host's point of view, so
    /// removing it again changes nothing.
    /// </summary>
    /// <param name="customerRef">The GoCardless customer id.</param>
    /// <param name="methodRef">The mandate id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the mandate is cancelled.</returns>
    /// <exception cref="InvalidOperationException">
    /// The mandate is not the customer's, or GoCardless refused to cancel a mandate that can be charged.
    /// </exception>
    public async Task RemoveAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        var mandate = await ReadOwnedMandateAsync(customerRef, methodRef, ct);
        if (!mandate.IsUsable)
        {
            return;
        }

        if (!await _api.CancelMandateAsync(methodRef, ct))
        {
            throw new InvalidOperationException("GoCardless: the mandate could not be cancelled.");
        }
    }

    /// <summary>Reads a mandate and checks it is the one asked for and belongs to the customer.</summary>
    /// <param name="customerRef">The GoCardless customer id.</param>
    /// <param name="methodRef">The mandate id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The mandate.</returns>
    /// <exception cref="ArgumentException">A reference is blank.</exception>
    /// <exception cref="InvalidOperationException">The answer is for another mandate, or the mandate is another customer's.</exception>
    private async Task<GoCardlessMandate> ReadOwnedMandateAsync(
        string customerRef, string methodRef, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customerRef);
        ArgumentException.ThrowIfNullOrWhiteSpace(methodRef);
        var mandate = await _api.GetMandateAsync(methodRef, ct);
        if (!mandate.IsFor(methodRef))
        {
            throw new InvalidOperationException("GoCardless: the answer is not for the mandate that was asked for.");
        }

        if (!mandate.BelongsTo(customerRef))
        {
            throw new InvalidOperationException("GoCardless: the mandate does not belong to the customer.");
        }

        return mandate;
    }

    /// <summary>
    /// Builds the stored method of a mandate. It is a <see cref="SavedMethodKind.Mandate"/>, not a card: it shows the bank
    /// as the brand and the last digits of the account, and it does not expire, which the SDK writes as month and year
    /// zero.
    /// </summary>
    /// <param name="id">The mandate id.</param>
    /// <param name="mandate">The mandate.</param>
    /// <param name="accounts">The bank accounts of the customer, among which the mandate's account is looked up.</param>
    /// <param name="isDefault">Whether this is the customer's default method.</param>
    /// <returns>The method.</returns>
    private static SavedMethod ToMethod(
        string id, GoCardlessMandate mandate, IReadOnlyList<GoCardlessBankAccount> accounts, bool isDefault)
    {
        var account = accounts.FirstOrDefault(a => a.Id is not null && a.Id == mandate.BankAccountId);
        return new SavedMethod(id, account?.BankName, account?.AccountNumberEnding, 0, 0, isDefault)
        {
            Kind = SavedMethodKind.Mandate,
        };
    }
}
