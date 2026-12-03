using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.GoCardless.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Application;

/// <summary>
/// Charges a stored method, a Direct Debit mandate, and finds a charge again by the host's idempotency key. A debit is
/// submitted to the banks and settles days later, so a charge is reported as taken only once GoCardless says the
/// payment is confirmed or paid out, and until then it is pending. The state of the payment is read by the one mapper
/// that reads every payment, so a stored charge and a hosted payment never disagree.
/// </summary>
internal sealed class GoCardlessStoredCharges
{
    /// <summary>
    /// How many pages of payments a search for a charge reads before it gives up. A page holds up to 500 payments of one
    /// customer, newest first, and the charge searched for is a recent one, so it is on the first page in practice; a
    /// search that reaches the limit throws instead of answering that the charge does not exist.
    /// </summary>
    private const int MaxSearchPages = 10;

    /// <summary>The calls to GoCardless.</summary>
    private readonly IGoCardlessApi _api;

    /// <summary>Logger for the warnings the payment mapper writes.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the stored charges.</summary>
    /// <param name="api">The calls to GoCardless.</param>
    /// <param name="logger">Logger for the warnings the payment mapper writes.</param>
    public GoCardlessStoredCharges(IGoCardlessApi api, ILogger logger)
    {
        _api = api;
        _logger = logger;
    }

    /// <summary>
    /// Takes a payment against a mandate. The mandate must be the customer's and able to be charged; a mandate that is
    /// not able to be charged, and a payment GoCardless judges invalid, are declined.
    /// </summary>
    /// <param name="instruction">The customer, mandate, amount, invoice reference and idempotency key.</param>
    /// <param name="currency">The currency the plugin charges in, which the caller has checked against the instruction.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How the charge stands: pending while the debit is submitted, succeeded once collected.</returns>
    /// <exception cref="ArgumentException">A reference or the idempotency key is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount is zero, negative or does not fit.</exception>
    /// <exception cref="InvalidOperationException">
    /// An answer is for another mandate or payment, or the mandate is another customer's, so nothing is charged.
    /// </exception>
    public async Task<StoredChargeResult> ChargeAsync(
        StoredChargeInstruction instruction, GoCardlessCurrency currency, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.CustomerRef);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.MethodRef);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.IdempotencyKey);

        var mandate = await _api.GetMandateAsync(instruction.MethodRef, ct);
        if (!mandate.IsFor(instruction.MethodRef))
        {
            throw new InvalidOperationException("GoCardless: the answer is not for the mandate that was asked for.");
        }

        if (!mandate.BelongsTo(instruction.CustomerRef))
        {
            throw new InvalidOperationException("GoCardless: the mandate does not belong to the customer.");
        }

        if (!mandate.IsUsable)
        {
            return Result(StoredChargeOutcome.Declined, null);
        }

        var payment = await _api.CreateMandatePaymentAsync(
            instruction.MethodRef,
            instruction.AmountMinor,
            currency,
            instruction.InvoiceReference,
            instruction.IdempotencyKey,
            GoCardlessRequestIds.ForCharge(instruction.IdempotencyKey),
            ct);
        if (payment is null)
        {
            return Result(StoredChargeOutcome.Declined, null);
        }

        var status = GoCardlessPaymentStatusMapper.Map(payment, RequirePaymentId(payment), _logger);
        return Result(OutcomeOf(status), status);
    }

    /// <summary>
    /// Finds the charge made under an idempotency key by reading the payments of the customer and matching the key the
    /// charge stored in its metadata.
    /// </summary>
    /// <param name="customerRef">The GoCardless customer id.</param>
    /// <param name="idempotencyKey">The host's idempotency key of the charge.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the charge exists, and how it stands now.</returns>
    /// <exception cref="ArgumentException">A reference or the key is blank.</exception>
    /// <exception cref="InvalidOperationException">
    /// The payments of the customer run to more pages than a search reads, so a charge that is not found cannot be said
    /// not to exist.
    /// </exception>
    public async Task<StoredChargeLookup> FindAsync(string customerRef, string idempotencyKey, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customerRef);
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);

        string? after = null;
        for (var page = 0; page < MaxSearchPages; page++)
        {
            var answer = await _api.ListPaymentsAsync(customerRef, after, ct);
            var payment = answer.Payments.FirstOrDefault(
                p => string.Equals(p.ChargeKey, idempotencyKey, StringComparison.Ordinal));
            if (payment is not null)
            {
                var status = GoCardlessPaymentStatusMapper.Map(payment, RequirePaymentId(payment), _logger);
                var charge = Result(OutcomeOf(status), status);
                return new StoredChargeLookup(
                    true, charge.Outcome, charge.TransactionId, charge.AmountMinor, charge.Currency, null);
            }

            if (answer.After is null)
            {
                return new StoredChargeLookup(false, null, null, null, null, null);
            }

            after = answer.After;
        }

        throw new InvalidOperationException(
            "GoCardless: the customer has more payments than a search reads, so the charge cannot be told from none.");
    }

    /// <summary>Reads the id of a payment GoCardless answered, which every payment it answers has.</summary>
    /// <param name="payment">The payment.</param>
    /// <returns>The id.</returns>
    /// <exception cref="InvalidOperationException">The payment carries no id, so its state cannot be trusted.</exception>
    private static string RequirePaymentId(GoCardlessPayment payment)
    {
        return string.IsNullOrEmpty(payment.Id)
            ? throw new InvalidOperationException("GoCardless: a payment came back without an id.")
            : payment.Id;
    }

    /// <summary>Turns the state the payment mapper reached into the outcome of a stored charge.</summary>
    /// <param name="status">The mapped payment.</param>
    /// <returns>Succeeded for a paid payment, declined for a declined one, otherwise pending.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The state is not a defined one.</exception>
    private static StoredChargeOutcome OutcomeOf(GatewayPaymentStatus status)
    {
        return status.State switch
        {
            GatewayPaymentState.Paid => StoredChargeOutcome.Succeeded,
            GatewayPaymentState.Declined or GatewayPaymentState.Reversed => StoredChargeOutcome.Declined,
            GatewayPaymentState.Pending => StoredChargeOutcome.Pending,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status.State, "Unknown payment state."),
        };
    }

    /// <summary>Builds the result of a charge; the transaction, amount and currency are reported only on success.</summary>
    /// <param name="outcome">How the charge ended.</param>
    /// <param name="status">The mapped payment, or <see langword="null"/> when there is none.</param>
    /// <returns>The result.</returns>
    private static StoredChargeResult Result(StoredChargeOutcome outcome, GatewayPaymentStatus? status)
    {
        return outcome == StoredChargeOutcome.Succeeded && status is not null
            ? new StoredChargeResult(outcome, status.TransactionId, status.AmountMinor, status.Currency, null)
            : new StoredChargeResult(outcome, null, null, null, null);
    }
}
