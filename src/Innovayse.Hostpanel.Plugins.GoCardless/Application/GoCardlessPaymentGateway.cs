using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.GoCardless.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Application;

/// <summary>
/// GoCardless payment gateway plugin. A payment is a GoCardless billing request that the payer completes on
/// GoCardless's own hosted pages, as an instant bank payment or, when the fallback is on and the bank cannot do that,
/// as a bank debit. The plugin reads the payment's state when the host asks for the status and refunds a settled
/// payment on request. A bank debit settles days after it is created, so a payment is reported as paid only once
/// GoCardless confirms it or has paid it out. The plugin has no webhook: the SDK gives a callback no way to settle a
/// payment, so settlement is the host's polling of <see cref="GetStatusAsync"/>, which always reads GoCardless's own
/// state. Configured from the admin Integrations page through the <c>integration:gocardless:*</c> settings.
/// </summary>
public sealed class GoCardlessPaymentGateway : PaymentGatewayBase, IPaymentPlugin
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "gocardless";

    /// <summary>
    /// The currency used until an administrator picks another, so a fresh install charges nothing unexpected.
    /// </summary>
    private const string DefaultCurrency = "EUR";

    /// <summary>The <c>mode</c> setting value that selects the sandbox token and host.</summary>
    private const string SandboxModeName = "sandbox";

    /// <summary>The <c>mode</c> setting value that selects the live token and host.</summary>
    private const string LiveModeName = "live";

    /// <summary>The raw status reported for a billing request GoCardless does not know.</summary>
    private const string NotFoundRawStatus = "not_found";

    /// <summary>HTTP client used for every call to GoCardless.</summary>
    private readonly HttpClient _http;

    /// <summary>The clock the request timeout of every call runs on.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes the gateway; called by the plugin activator.</summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    public GoCardlessPaymentGateway(
        IConfiguration configuration,
        ILogger<GoCardlessPaymentGateway> logger,
        IHttpClientFactory httpClientFactory)
        : this(configuration, logger, httpClientFactory, TimeProvider.System)
    {
    }

    /// <summary>Initializes the gateway with the clock its request timeouts run on; tests drive that clock.</summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    /// <param name="time">The clock the request timeout of every call runs on.</param>
    internal GoCardlessPaymentGateway(
        IConfiguration configuration,
        ILogger<GoCardlessPaymentGateway> logger,
        IHttpClientFactory httpClientFactory,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(time);

        _http = httpClientFactory.CreateClient(PluginId);
        _time = time;
    }

    /// <inheritdoc/>
    public string CurrencyCode => ConfiguredCurrency().Numeric;

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">The return URL is not an absolute https address.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The amount is zero, negative or does not fit the 32-bit integer GoCardless takes.
    /// </exception>
    /// <exception cref="GoCardlessRejectedException">
    /// GoCardless named a payer address that is not its own hosted page, which is never followed.
    /// </exception>
    /// <exception cref="Exception">
    /// A failure of the GoCardless call: GoCardless refused it, answered unreadably or from another address, or could
    /// not be reached in time.
    /// </exception>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        // https only: the payer is sent back to this address, so it must not travel in clear.
        if (!Uri.TryCreate(instruction.ReturnUrl, UriKind.Absolute, out var returnUri)
            || returnUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("The return URL must be an absolute https address.", nameof(instruction));
        }

        var currency = ConfiguredCurrency();
        var fallback = ConfiguredBankDebitFallback();
        var mode = ConfiguredMode();
        var client = CreateClient(mode);

        var key = GoCardlessRequestIds.ForBillingRequest(
            instruction.OrderNumber, instruction.AmountMinor, currency.Alpha, instruction.ReturnUrl, fallback);
        var billingRequest = await client.CreateBillingRequestAsync(instruction, currency, fallback, key, ct);
        if (string.IsNullOrEmpty(billingRequest.Id))
        {
            throw new GoCardlessApiException(
                GoCardlessOperations.CreateBillingRequest, GoCardlessFailureKind.UnreadableBody);
        }

        var hostedPage = await client.CreateFlowAsync(billingRequest.Id, instruction.ReturnUrl, ct);

        if (hostedPage is null)
        {
            throw new GoCardlessApiException(GoCardlessOperations.CreateFlow, GoCardlessFailureKind.UnreadableBody);
        }

        // The payer is sent to whatever address GoCardless names, so only a hosted page of this environment passes.
        if (!GoCardlessHosts.IsHostedPageUrl(mode, hostedPage))
        {
            throw new GoCardlessRejectedException(GoCardlessRejection.ForeignHostedPage);
        }

        return new PaymentSession(billingRequest.Id, hostedPage);
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">
    /// GoCardless does not know the billing request under the token of the mode, but does under the other mode's token.
    /// </exception>
    /// <exception cref="Exception">
    /// A failure of the GoCardless call, or of the look under the other mode's token: a refusal for a reason other than
    /// a missing billing request, or GoCardless could not be reached in time. It is never read as declined.
    /// </exception>
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);
        var client = CreateClient();

        GoCardlessBillingRequest billingRequest;
        try
        {
            billingRequest = await client.GetBillingRequestAsync(gatewayOrderId, ct);
        }
        catch (GoCardlessApiException ex) when (ex.IsResourceNotFound)
        {
            await ThrowWhenInTheOtherModeAsync(gatewayOrderId, ct);

            // Only a billing request GoCardless says it does not know is declined; every other failure is raised.
            return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, NotFoundRawStatus);
        }

        return await MapBillingRequestAsync(client, billingRequest, gatewayOrderId, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Not supported: this overload carries no refund id, so a repeat could not be told from a new refund. The host
    /// calls <see cref="RefundAsync(RefundInstruction, CancellationToken)"/> instead.
    /// </remarks>
    /// <exception cref="NotSupportedException">Always: a GoCardless refund needs the host's refund id.</exception>
    public Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        throw new NotSupportedException(
            "GoCardless refunds need the host's refund id; use the overload that takes a RefundInstruction.");
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The payment is read first. GoCardless reports the total it has refunded on the payment; when that total already
    /// reaches <see cref="RefundInstruction.AlreadyRefundedMinor"/> plus this amount the refund is a retry, and the
    /// refund carrying the host's <see cref="RefundInstruction.RefundId"/> in its metadata is looked up and its
    /// reference answered. Otherwise the refund is sent with a digest of the host's refund id as the
    /// <c>Idempotency-Key</c> and with the new refunded total as <c>total_amount_confirmation</c>, which GoCardless
    /// refuses when it does not match what it has refunded. A total that cannot be read throws and nothing is sent. A
    /// refund made in the GoCardless dashboard raises the total too, so it can make a host refund look like a retry;
    /// that refund then throws instead of paying twice.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The amount is zero, negative or too large, or the already refunded amount is negative or too large.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The answer is for another billing request or payment, the payment is not settled, is in a currency this plugin
    /// does not settle in, reports no readable refunded total, or the refund total already reached cannot be attributed
    /// to this refund, so nothing is sent.
    /// </exception>
    /// <exception cref="GoCardlessRejectedException">
    /// The refund did not happen (it was cancelled, bounced, returned or is in a status this plugin does not know), so
    /// it is never reported as done.
    /// </exception>
    /// <exception cref="Exception">
    /// A failure of the GoCardless call: GoCardless refused the refund, or could not be reached in time. A refund
    /// request that timed out may still have been made, so it is raised, and the host's retry finds it through the
    /// refunded total.
    /// </exception>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.GatewayOrderId);

        // A blank id would protect nothing and match every refund that carries no id, so it is refused before any call.
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.RefundId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(instruction.AmountMinor);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(instruction.AmountMinor, GoCardlessAmounts.MaxMinor);
        ArgumentOutOfRangeException.ThrowIfNegative(instruction.AlreadyRefundedMinor);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(instruction.AlreadyRefundedMinor, GoCardlessAmounts.MaxMinor);

        var client = CreateClient();
        var (paymentId, payment) = await ReadSettledPaymentAsync(client, instruction.GatewayOrderId, ct);
        if (GoCardlessCurrencies.FromAlpha(payment.CurrencyCode) is null)
        {
            throw new InvalidOperationException(
                "GoCardless: the payment is in a currency this plugin does not settle in, so it cannot be refunded.");
        }

        var refunded = GoCardlessAmounts.ReadTotal(payment.AmountRefunded)
            ?? throw new InvalidOperationException(
                "GoCardless: the refunded total of the payment cannot be read, so nothing is refunded.");

        // GoCardless reports a total, not a per-refund record: a total that reaches the earlier total plus this amount
        // means the refund landed.
        if (refunded >= instruction.AlreadyRefundedMinor + instruction.AmountMinor)
        {
            return await FindEarlierRefundAsync(client, paymentId, instruction.RefundId, ct);
        }

        var total = refunded + instruction.AmountMinor;
        if (total > GoCardlessAmounts.MaxMinor)
        {
            throw new InvalidOperationException(
                "GoCardless: the refunded total would be more than GoCardless can hold, so nothing is refunded.");
        }

        var key = GoCardlessRequestIds.ForRefund(instruction.RefundId);
        var refund = await client.CreateRefundAsync(
            paymentId, instruction.AmountMinor, total, instruction.RefundId, key, ct);
        var status = GoCardlessStatusWords.Parse(refund.Status, GoCardlessRefundStatus.Unknown);
        if (string.IsNullOrEmpty(refund.Id) || !IsAccepted(status))
        {
            Logger.LogWarning("GoCardless refund of payment {PaymentId} ended with status {Status}", paymentId, status);
            throw new GoCardlessRejectedException(GoCardlessRejection.RefundNotDone);
        }

        return refund.Id;
    }

    /// <summary>Tells whether a refund status is one that moves, or has moved, money back.</summary>
    /// <param name="status">The parsed refund status.</param>
    /// <returns>
    /// <see langword="false"/> for a cancelled, bounced, returned or unknown status, which is never reported as done.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="status"/> is not a defined status.</exception>
    private static bool IsAccepted(GoCardlessRefundStatus status)
    {
        return status switch
        {
            GoCardlessRefundStatus.Created => true,
            GoCardlessRefundStatus.PendingSubmission => true,
            GoCardlessRefundStatus.Submitted => true,
            GoCardlessRefundStatus.Paid => true,
            GoCardlessRefundStatus.Unknown => false,
            GoCardlessRefundStatus.Cancelled => false,
            GoCardlessRefundStatus.Bounced => false,
            GoCardlessRefundStatus.FundsReturned => false,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown refund status."),
        };
    }

    /// <summary>Looks for the refund already made under the host's refund id, which is the answer of a retry.</summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="paymentId">The payment id.</param>
    /// <param name="hostRefundId">The host's refund id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The id of the earlier refund.</returns>
    /// <exception cref="InvalidOperationException">
    /// No refund on the first page carries the id, so the refunded total cannot be attributed to this refund and a new
    /// one is not risked, because it could pay the payer twice.
    /// </exception>
    private static async Task<string> FindEarlierRefundAsync(
        IGoCardlessApi client, string paymentId, string hostRefundId, CancellationToken ct)
    {
        var page = await client.ListRefundsAsync(paymentId, ct);
        var earlier = page.Refunds.FirstOrDefault(r => r.HostRefundId == hostRefundId
            && IsAccepted(GoCardlessStatusWords.Parse(r.Status, GoCardlessRefundStatus.Unknown)));
        if (earlier?.Id is not null)
        {
            return earlier.Id;
        }

        // Failing closed: refunding again could pay the payer twice.
        throw new InvalidOperationException(page.HasMore
            ? "GoCardless: the payment has more refunds than one page lists, "
                + "so a retry cannot be told from a new refund."
            : "GoCardless: the payment has already refunded this much, but no refund carries the host's refund id, "
                + "so nothing is refunded.");
    }

    /// <summary>
    /// Maps a billing request, and the payment it created once it is fulfilled, to the host's status.
    /// </summary>
    /// <param name="client">The client to read the payment with.</param>
    /// <param name="billingRequest">The billing request as GoCardless reports it.</param>
    /// <param name="requestedId">The billing request id the host asked about.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Declined for a cancelled billing request, the state of the payment for a fulfilled one, otherwise pending.
    /// </returns>
    /// <exception cref="GoCardlessApiException">
    /// GoCardless refused the payment read or could not be reached.
    /// </exception>
    private async Task<GatewayPaymentStatus> MapBillingRequestAsync(
        IGoCardlessApi client, GoCardlessBillingRequest billingRequest, string requestedId, CancellationToken ct)
    {
        if (!billingRequest.IsFor(requestedId))
        {
            Logger.LogWarning(
                "GoCardless billing request {BillingRequestId} was asked for but the answer is for another one, "
                + "so it is reported as pending",
                requestedId);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, billingRequest.Status);
        }

        switch (GoCardlessStatusWords.Parse(billingRequest.Status, GoCardlessBillingRequestStatus.Unknown))
        {
            case GoCardlessBillingRequestStatus.Cancelled:
                return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, billingRequest.Status);
            case GoCardlessBillingRequestStatus.Fulfilled:
                break;
            case GoCardlessBillingRequestStatus.Unknown:
            case GoCardlessBillingRequestStatus.Pending:
            case GoCardlessBillingRequestStatus.ReadyToFulfil:
            case GoCardlessBillingRequestStatus.Fulfilling:
                return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, billingRequest.Status);
            default:
                throw new ArgumentOutOfRangeException(nameof(billingRequest), "Unknown billing request status.");
        }

        if (string.IsNullOrEmpty(billingRequest.PaymentId))
        {
            Logger.LogWarning(
                "GoCardless billing request {BillingRequestId} is fulfilled but names no payment, "
                + "so it is reported as pending",
                requestedId);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, billingRequest.Status);
        }

        var payment = await client.GetPaymentAsync(billingRequest.PaymentId, ct);
        return GoCardlessPaymentStatusMapper.Map(payment, billingRequest.PaymentId, Logger);
    }

    /// <summary>
    /// Reads the payment of a billing request and checks that it can be refunded: it is the right payment and it is
    /// confirmed or paid out, so money is never moved on an unverified payment.
    /// </summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="billingRequestId">The billing request id, the gateway order id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The payment id the billing request names and the payment as GoCardless reports it.</returns>
    /// <exception cref="InvalidOperationException">
    /// The answer is for another billing request or payment, or the payment is not settled.
    /// </exception>
    /// <exception cref="GoCardlessApiException">GoCardless refused a call or could not be reached.</exception>
    private static async Task<(string PaymentId, GoCardlessPayment Payment)> ReadSettledPaymentAsync(
        IGoCardlessApi client, string billingRequestId, CancellationToken ct)
    {
        var billingRequest = await client.GetBillingRequestAsync(billingRequestId, ct);
        if (!billingRequest.IsFor(billingRequestId))
        {
            throw new InvalidOperationException(
                "GoCardless: the answer is not for the billing request that was asked for, so it cannot be refunded.");
        }

        var requestStatus = GoCardlessStatusWords.Parse(billingRequest.Status, GoCardlessBillingRequestStatus.Unknown);
        if (requestStatus != GoCardlessBillingRequestStatus.Fulfilled || string.IsNullOrEmpty(billingRequest.PaymentId))
        {
            throw new InvalidOperationException(
                "GoCardless: the billing request has no payment yet, so it cannot be refunded.");
        }

        var payment = await client.GetPaymentAsync(billingRequest.PaymentId, ct);
        if (!payment.IsFor(billingRequest.PaymentId))
        {
            throw new InvalidOperationException(
                "GoCardless: the answer is not for the payment that was asked for, so it cannot be refunded.");
        }

        var status = GoCardlessStatusWords.Parse(payment.Status, GoCardlessPaymentStatus.Unknown);
        if (status is not (GoCardlessPaymentStatus.Confirmed or GoCardlessPaymentStatus.PaidOut))
        {
            throw new InvalidOperationException(
                "GoCardless: the payment is not confirmed or paid out, so it cannot be refunded.");
        }

        return (billingRequest.PaymentId, payment);
    }

    /// <summary>
    /// Called when GoCardless does not know a billing request under the token of the current mode. If the token of the
    /// other mode is saved and GoCardless knows the billing request under it, the payment was made in the other mode,
    /// which is a setup mistake the administrator must see, not a payment that never existed. Only GoCardless's own
    /// "does not exist" answer under the other token counts as "not there"; any other answer (a refused token, a rate
    /// limit, an outage, a timeout, a bare 404) is raised, since the question was not answered.
    /// </summary>
    /// <param name="billingRequestId">The billing request id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the check is done.</returns>
    /// <exception cref="InvalidOperationException">The billing request exists under the other mode's token.</exception>
    /// <exception cref="GoCardlessApiException">
    /// GoCardless refused the look under the other token for a reason other than a missing billing request, or could
    /// not be reached, so the question stays unanswered.
    /// </exception>
    private async Task ThrowWhenInTheOtherModeAsync(string billingRequestId, CancellationToken ct)
    {
        var mode = ConfiguredMode();
        var other = OtherMode(mode);
        if (!HasUsableAccessToken(other))
        {
            return;
        }

        try
        {
            await CreateClient(other).GetBillingRequestAsync(billingRequestId, ct);
        }
        catch (GoCardlessApiException ex) when (ex.IsResourceNotFound)
        {
            return;
        }

        throw new InvalidOperationException(
            $"GoCardless: the payment exists in {ModeName(other)} mode, "
            + $"but the plugin is set to {ModeName(mode)} mode. "
            + "Set the 'mode' setting to match the payment.");
    }

    /// <summary>Gets the low-level client for the plugin's current mode.</summary>
    /// <returns>A configured <see cref="IGoCardlessApi"/>.</returns>
    /// <exception cref="InvalidOperationException">
    /// The mode setting is not understood, or the token of the mode is missing or does not belong to it.
    /// </exception>
    private IGoCardlessApi CreateClient()
    {
        return CreateClient(ConfiguredMode());
    }

    /// <summary>
    /// Gets the low-level client for the token and host of one mode. It holds no state beyond the token, so it is built
    /// per call and a changed setting takes effect at once. This is the only place a client is built.
    /// </summary>
    /// <param name="mode">The mode whose token authorises the calls and whose host receives them.</param>
    /// <returns>A configured <see cref="IGoCardlessApi"/>.</returns>
    /// <exception cref="InvalidOperationException">
    /// The token of the mode is missing or does not belong to the mode.
    /// </exception>
    private IGoCardlessApi CreateClient(GoCardlessMode mode)
    {
        var settingKey = AccessTokenSetting(mode);
        var token = ConfiguredAccessToken(mode)
            ?? throw new InvalidOperationException($"GoCardless: '{settingKey}' setting is required.");

        // A live token in sandbox mode (or the reverse) is refused before any call; the message names the setting,
        // never the token.
        if (!GoCardlessAccessTokens.Matches(mode, token))
        {
            throw new InvalidOperationException(
                $"GoCardless: the '{settingKey}' setting must start with '{GoCardlessAccessTokens.Prefix(mode)}'.");
        }

        return new GoCardlessApiClient(_http, mode, token, Logger, _time);
    }

    /// <summary>Tells whether the token of a mode is saved and has the shape of that mode's token.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns><see langword="true"/> when a client for the mode can be built.</returns>
    private bool HasUsableAccessToken(GoCardlessMode mode)
    {
        var token = ConfiguredAccessToken(mode);
        return token is not null && GoCardlessAccessTokens.Matches(mode, token);
    }

    /// <summary>Reads the access token of a mode, without the spaces a pasted token often carries.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The trimmed token, or <see langword="null"/> when the setting is empty.</returns>
    private string? ConfiguredAccessToken(GoCardlessMode mode)
    {
        var value = GetConfig(AccessTokenSetting(mode))?.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }

    /// <summary>Gets the setting key that holds the access token of a mode.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The setting key.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    private static string AccessTokenSetting(GoCardlessMode mode)
    {
        return mode switch
        {
            GoCardlessMode.Sandbox => GoCardlessConfigKeys.SandboxAccessToken,
            GoCardlessMode.Live => GoCardlessConfigKeys.LiveAccessToken,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown GoCardless mode."),
        };
    }

    /// <summary>Gets the name of a mode as the <c>mode</c> setting writes it.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The name.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    private static string ModeName(GoCardlessMode mode)
    {
        return mode switch
        {
            GoCardlessMode.Sandbox => SandboxModeName,
            GoCardlessMode.Live => LiveModeName,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown GoCardless mode."),
        };
    }

    /// <summary>Gets the mode that is not the given one.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The other mode.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    private static GoCardlessMode OtherMode(GoCardlessMode mode)
    {
        return mode switch
        {
            GoCardlessMode.Sandbox => GoCardlessMode.Live,
            GoCardlessMode.Live => GoCardlessMode.Sandbox,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown GoCardless mode."),
        };
    }

    /// <summary>
    /// Reads the <c>mode</c> setting; an empty one means the sandbox, so a half-configured plugin moves no real money.
    /// </summary>
    /// <returns>The mode.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting holds something other than <c>sandbox</c> or <c>live</c>.
    /// </exception>
    private GoCardlessMode ConfiguredMode()
    {
        var raw = GetConfig(GoCardlessConfigKeys.Mode)?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            return GoCardlessMode.Sandbox;
        }

        return raw.ToLowerInvariant() switch
        {
            SandboxModeName => GoCardlessMode.Sandbox,
            LiveModeName => GoCardlessMode.Live,
            _ => throw new InvalidOperationException(
                $"GoCardless: the 'mode' setting must be '{SandboxModeName}' or '{LiveModeName}'."),
        };
    }

    /// <summary>Reads the <c>currency</c> setting, defaulting to euros.</summary>
    /// <returns>The currency.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting names a currency this plugin does not take payments in.
    /// </exception>
    private GoCardlessCurrency ConfiguredCurrency()
    {
        var raw = GetConfig(GoCardlessConfigKeys.Currency);
        var alpha = string.IsNullOrWhiteSpace(raw) ? DefaultCurrency : raw.Trim();
        return GoCardlessCurrencies.FromAlpha(alpha)
            ?? throw new InvalidOperationException(
                $"GoCardless: '{alpha}' is not a currency this plugin takes payments in.");
    }

    /// <summary>Reads the <c>bank_debit_fallback</c> setting; an empty one means the fallback is on.</summary>
    /// <returns>
    /// <see langword="true"/> when a payer whose bank cannot do an instant bank payment may pay by bank debit.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// The setting holds something other than <c>true</c> or <c>false</c>.
    /// </exception>
    private bool ConfiguredBankDebitFallback()
    {
        var raw = GetConfig(GoCardlessConfigKeys.BankDebitFallback)?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            return true;
        }

        return bool.TryParse(raw, out var enabled)
            ? enabled
            : throw new InvalidOperationException(
                $"GoCardless: the '{GoCardlessConfigKeys.BankDebitFallback}' setting must be 'true' or 'false'.");
    }
}
