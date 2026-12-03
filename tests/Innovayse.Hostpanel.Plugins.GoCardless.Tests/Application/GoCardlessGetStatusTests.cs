using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions.Enums;
using Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Application;

/// <summary>
/// Reading a payment's state: how each GoCardless status maps to the host's states, and what is reported when paid.
/// </summary>
public sealed class GoCardlessGetStatusTests
{
    /// <summary>Sets up a fulfilled billing request that names the sample payment, and the payment itself.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="payment">The payment answer.</param>
    private static void GivenAPayment(GatewayHarness harness, string payment)
    {
        var billingRequest = GoCardlessSamples.BillingRequest("fulfilled");
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, billingRequest);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentPath, HttpStatusCode.OK, payment);
    }

    /// <summary>Asks the gateway of a harness for the status of the sample billing request.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The status the gateway reports.</returns>
    private static Task<GatewayPaymentStatus> StatusAsync(GatewayHarness harness)
    {
        return harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);
    }

    /// <summary>Tells whether a harness's logger holds a warning that contains a text.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="text">The text to look for.</param>
    /// <returns><see langword="true"/> when a warning contains the text.</returns>
    private static bool Warned(GatewayHarness harness, string text)
    {
        return harness.Logger.Entries.Any(
            entry => entry.Level == LogLevel.Warning && entry.Message.Contains(text, StringComparison.Ordinal));
    }

    /// <summary>
    /// A confirmed or paid out payment is paid, with the payment id, the amount in minor units and the currency.
    /// </summary>
    /// <param name="raw">The GoCardless payment status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("confirmed")]
    [InlineData("paid_out")]
    public async Task GetStatusAsync_SettledPayment_ReportsPaid(string raw)
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness, GoCardlessSamples.Payment(raw));

        var status = await StatusAsync(harness);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(GoCardlessSamples.PaymentId, status.TransactionId);
        Assert.Equal(1050, status.AmountMinor);
        Assert.Equal("978", status.Currency);
        Assert.Equal(raw, status.RawStatus);
    }

    /// <summary>A pound payment is reported with its own numeric currency.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_PoundPayment_ReportsItsCurrency()
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness, GoCardlessSamples.Payment("confirmed", "2500", "GBP"));

        var status = await StatusAsync(harness);

        Assert.Equal(2500, status.AmountMinor);
        Assert.Equal("826", status.Currency);
    }

    /// <summary>A bank debit GoCardless has not confirmed yet is pending and carries no transaction.</summary>
    /// <param name="raw">The GoCardless payment status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("pending_customer_approval")]
    [InlineData("pending_submission")]
    [InlineData("submitted")]
    [InlineData("something_new")]
    public async Task GetStatusAsync_UnsettledPayment_ReportsPending(string raw)
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness, GoCardlessSamples.Payment(raw));

        var status = await StatusAsync(harness);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
        Assert.Equal(raw, status.RawStatus);
    }

    /// <summary>A cancelled or denied payment is declined, with no warning.</summary>
    /// <param name="raw">The GoCardless payment status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("cancelled")]
    [InlineData("customer_approval_denied")]
    public async Task GetStatusAsync_CancelledOrDeniedPayment_ReportsDeclinedWithoutWarning(string raw)
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness, GoCardlessSamples.Payment(raw));

        var status = await StatusAsync(harness);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Null(status.TransactionId);
        Assert.DoesNotContain(harness.Logger.Entries, entry => entry.Level == LogLevel.Warning);
    }

    /// <summary>
    /// A failed or charged back payment is reported as reversed, with the raw status as the reason, and warned about:
    /// GoCardless reaches both also after a payment was confirmed, so a host that recorded it reverses it.
    /// </summary>
    /// <param name="raw">The GoCardless payment status.</param>
    /// <param name="named">The status as the warning names it.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("failed", "Failed")]
    [InlineData("charged_back", "ChargedBack")]
    public async Task GetStatusAsync_FailedOrChargedBackPayment_ReportsReversedAndWarns(string raw, string named)
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness, GoCardlessSamples.Payment(raw));

        var status = await StatusAsync(harness);

        Assert.Equal(GatewayPaymentState.Reversed, status.State);
        Assert.Equal(raw, status.RawStatus);
        Assert.Null(status.TransactionId);
        Assert.True(Warned(harness, GoCardlessSamples.PaymentId));
        Assert.True(Warned(harness, named));
        Assert.True(Warned(harness, "reported as reversed"));
    }

    /// <summary>A billing request the payer has not finished is pending and the payment is not read.</summary>
    /// <param name="raw">The GoCardless billing request status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("pending")]
    [InlineData("ready_to_fulfil")]
    [InlineData("fulfilling")]
    [InlineData("something_new")]
    public async Task GetStatusAsync_UnfinishedBillingRequest_ReportsPending(string raw)
    {
        using var harness = new GatewayHarness();
        var billingRequest = GoCardlessSamples.BillingRequest(raw, null);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, billingRequest);

        var status = await StatusAsync(harness);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A cancelled billing request is declined.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_CancelledBillingRequest_ReportsDeclined()
    {
        using var harness = new GatewayHarness();
        var billingRequest = GoCardlessSamples.BillingRequest("cancelled", null);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, billingRequest);

        var status = await StatusAsync(harness);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
    }

    /// <summary>
    /// A fulfilled billing request that names no payment will never get one, so it is declined with a warning, never
    /// paid and never left pending for ever.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_FulfilledWithoutPayment_ReportsDeclinedWithWarning()
    {
        using var harness = new GatewayHarness();
        var billingRequest = GoCardlessSamples.BillingRequest("fulfilled", null);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, billingRequest);

        var status = await StatusAsync(harness);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Null(status.TransactionId);
        Assert.True(Warned(harness, "names no payment"));
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, GoCardlessSamples.PaymentPath));
    }

    /// <summary>
    /// A paid payment whose billing request also created a mandate reports the mandate as the saved method, so the host
    /// can charge it later.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_PaidPaymentWithMandate_ReportsTheSavedMethod()
    {
        using var harness = new GatewayHarness();
        var billingRequest = GoCardlessSamples.BillingRequest(
            "fulfilled", GoCardlessSamples.PaymentId, mandateId: GoCardlessSamples.MandateId);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, billingRequest);
        harness.Handler.Reply(
            HttpMethod.Get, GoCardlessSamples.PaymentPath, HttpStatusCode.OK, GoCardlessSamples.Payment("confirmed"));
        harness.Handler.Reply(
            HttpMethod.Get, GoCardlessSamples.MandatePath, HttpStatusCode.OK, GoCardlessSamples.Mandate("active"));
        harness.Handler.Reply(
            HttpMethod.Get, GoCardlessSamples.BankAccountsPath, HttpStatusCode.OK, GoCardlessSamples.BankAccountList());

        var status = await StatusAsync(harness);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(
            new SavedMethod(GoCardlessSamples.MandateId, "Synthetic Bank", "11", 0, 0, false)
            {
                Kind = SavedMethodKind.Mandate,
            },
            status.SavedMethod);
    }

    /// <summary>A payment that is not yet paid reads no mandate, so no method is reported with it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_UnpaidPaymentWithMandate_ReportsNoMethodAndReadsNoMandate()
    {
        using var harness = new GatewayHarness();
        var billingRequest = GoCardlessSamples.BillingRequest(
            "fulfilled", GoCardlessSamples.PaymentId, mandateId: GoCardlessSamples.MandateId);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, billingRequest);
        harness.Handler.Reply(
            HttpMethod.Get, GoCardlessSamples.PaymentPath, HttpStatusCode.OK, GoCardlessSamples.Payment("submitted"));

        var status = await StatusAsync(harness);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.SavedMethod);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, GoCardlessSamples.MandatePath));
    }

    /// <summary>
    /// A mandate that cannot be read never fails a payment that is paid: the payment is reported paid without a method,
    /// with a warning.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_PaidPaymentWhoseMandateCannotBeRead_IsStillPaidWithoutAMethod()
    {
        using var harness = new GatewayHarness();
        var billingRequest = GoCardlessSamples.BillingRequest(
            "fulfilled", GoCardlessSamples.PaymentId, mandateId: GoCardlessSamples.MandateId);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, billingRequest);
        harness.Handler.Reply(
            HttpMethod.Get, GoCardlessSamples.PaymentPath, HttpStatusCode.OK, GoCardlessSamples.Payment("confirmed"));
        harness.Handler.Reply(
            HttpMethod.Get, GoCardlessSamples.MandatePath, HttpStatusCode.InternalServerError, "oops");

        var status = await StatusAsync(harness);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Null(status.SavedMethod);
        Assert.True(Warned(harness, "could not be read"));
    }

    /// <summary>An answer for another billing request is pending with a warning, whatever status it carries.</summary>
    /// <param name="raw">The billing request status of the answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("fulfilled")]
    [InlineData("cancelled")]
    public async Task GetStatusAsync_AnswerForAnotherBillingRequest_ReportsPendingWithWarning(string raw)
    {
        using var harness = new GatewayHarness();
        var answer = GoCardlessSamples.BillingRequest(raw, id: "BRQ0000OTHER");
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, answer);

        var status = await StatusAsync(harness);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.True(Warned(harness, "another one"));
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// An answer for another payment is pending with a warning, even when it says confirmed or failed.
    /// </summary>
    /// <param name="raw">The payment status of the answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("confirmed")]
    [InlineData("failed")]
    public async Task GetStatusAsync_AnswerForAnotherPayment_ReportsPendingWithWarning(string raw)
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness, GoCardlessSamples.Payment(raw, id: "PM0000OTHER"));

        var status = await StatusAsync(harness);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
        Assert.True(Warned(harness, "another payment"));
    }

    /// <summary>
    /// A settled payment whose amount is missing, zero, negative or too large, or whose currency is missing or unknown,
    /// is pending with a warning, never paid.
    /// </summary>
    /// <param name="amount">The amount as a JSON number, or <see langword="null"/> for none.</param>
    /// <param name="currency">The currency, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null, "EUR")]
    [InlineData("0", "EUR")]
    [InlineData("-5", "EUR")]
    [InlineData("2147483648", "EUR")]
    [InlineData("1050", null)]
    [InlineData("1050", "AMD")]
    public async Task GetStatusAsync_SettledAnswerThatDoesNotCheckOut_ReportsPendingWithWarning(
        string? amount, string? currency)
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness, GoCardlessSamples.Payment("confirmed", amount, currency));

        var status = await StatusAsync(harness);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
        Assert.Null(status.Currency);
        Assert.True(Warned(harness, "does not check out"));
    }

    /// <summary>A billing request GoCardless says does not exist is declined.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ResourceNotFound_ReportsDeclined()
    {
        using var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            HttpStatusCode.NotFound,
            GoCardlessSamples.ResourceNotFoundError);

        var status = await StatusAsync(harness);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
    }

    /// <summary>
    /// A bare 404, one that is not GoCardless's own "does not exist" answer, is raised, never declined.
    /// </summary>
    /// <param name="body">The body of the 404.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("")]
    [InlineData("<html>not found</html>")]
    [InlineData("{\"error\":{\"type\":\"invalid_api_usage\",\"errors\":[{\"reason\":\"other_reason\"}]}}")]
    [InlineData("{\"error\":{\"type\":\"gocardless\",\"errors\":[{\"reason\":\"resource_not_found\"}]}}")]
    public async Task GetStatusAsync_BareNotFound_RaisesInsteadOfDeclining(string body)
    {
        using var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.NotFound, body);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => StatusAsync(harness));

        Assert.Equal(HttpStatusCode.NotFound, ex.HttpStatus);
        Assert.False(ex.IsResourceNotFound);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// A payment the billing request names but GoCardless does not know is raised, never declined: only the billing
    /// request being unknown declines the payment.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_MissingPaymentOfKnownBillingRequest_Raises()
    {
        using var harness = new GatewayHarness();
        var billingRequest = GoCardlessSamples.BillingRequest("fulfilled");
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, billingRequest);
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.PaymentPath,
            HttpStatusCode.NotFound,
            GoCardlessSamples.ResourceNotFoundError);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => StatusAsync(harness));

        Assert.Equal(HttpStatusCode.NotFound, ex.HttpStatus);
    }

    /// <summary>A refusal or an outage is raised, never read as a state, so the host asks again.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task GetStatusAsync_RefusalOrOutage_RaisesInsteadOfDeclining(HttpStatusCode status)
    {
        using var harness = new GatewayHarness();
        var refusal = GoCardlessSamples.Error("invalid_api_usage", "refused");
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, status, refusal);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => StatusAsync(harness));

        Assert.Equal(status, ex.HttpStatus);
    }

    /// <summary>A rate limit and an outage of GoCardless are raised with their own kinds, never a state.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="kind">The name of the kind the status must raise.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, nameof(GoCardlessFailureKind.RateLimited))]
    [InlineData(HttpStatusCode.InternalServerError, nameof(GoCardlessFailureKind.ServerError))]
    [InlineData(HttpStatusCode.ServiceUnavailable, nameof(GoCardlessFailureKind.ServerError))]
    public async Task GetStatusAsync_RateLimitOrOutage_RaisesItsKind(HttpStatusCode status, string kind)
    {
        using var harness = new GatewayHarness();
        var refusal = GoCardlessSamples.Error("gocardless", "refused");
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, status, refusal);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => StatusAsync(harness));

        Assert.Equal(Enum.Parse<GoCardlessFailureKind>(kind), ex.Kind);
        Assert.Equal(status, ex.HttpStatus);
    }

    /// <summary>
    /// An answer whose body breaks while it is read, after the headers arrived, is raised as a transport failure
    /// without an inner exception, never read as declined, and the other mode is not asked.
    /// </summary>
    /// <param name="status">The HTTP status of the answer whose body breaks.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task GetStatusAsync_BodyReadBreaks_RaisesTransportInsteadOfDeclining(HttpStatusCode status)
    {
        using var harness = new GatewayHarness();
        harness.Handler.ReplyWith(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            new FakeReply(status, string.Empty, BodyReadFails: true));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => StatusAsync(harness));

        Assert.Equal(GoCardlessFailureKind.Transport, ex.Kind);
        Assert.Null(ex.InnerException);
        Assert.Single(harness.Handler.Requests);
        Assert.DoesNotContain(FakeInterruptions.ConnectionDetail, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>An unreadable answer is raised, not read as a state.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_UnexpectedJson_RaisesUnreadableBody()
    {
        using var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, "{\"unexpected\":{}}");

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => StatusAsync(harness));

        Assert.Equal(GoCardlessFailureKind.UnreadableBody, ex.Kind);
        Assert.Null(ex.HttpStatus);
    }

    /// <summary>
    /// A call that times out or cannot reach GoCardless is raised with its own kind, never read as declined, and the
    /// other mode is not asked.
    /// </summary>
    /// <param name="kind">The name of the kind of failure.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(nameof(GoCardlessFailureKind.Timeout))]
    [InlineData(nameof(GoCardlessFailureKind.Transport))]
    public async Task GetStatusAsync_TimeoutOrTransportFailure_RaisesInsteadOfDeclining(string kind)
    {
        var expected = Enum.Parse<GoCardlessFailureKind>(kind);
        using var harness = new GatewayHarness();
        harness.Handler.Interrupt(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, FakeInterruptions.Of(expected));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => StatusAsync(harness));

        Assert.Equal(expected, ex.Kind);
        Assert.Single(harness.Handler.Requests);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(FakeInterruptions.ConnectionDetail, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A call GoCardless leaves unanswered for thirty seconds on the gateway's clock is raised as a timeout and never
    /// read as declined, so the host asks again.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_NoAnswerForThirtySeconds_RaisesTimeoutInsteadOfDeclining()
    {
        var time = new FakeTimeProvider();
        using var harness = new GatewayHarness(time: time);
        harness.Handler.Interrupt(
            HttpMethod.Get, GoCardlessSamples.BillingRequestPath, ct => Task.Delay(Timeout.InfiniteTimeSpan, ct));
        var pending = StatusAsync(harness);

        time.Advance(TimeSpan.FromSeconds(30));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => pending);
        Assert.Equal(GoCardlessFailureKind.Timeout, ex.Kind);
    }

    /// <summary>A blank order id is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_BlankId_RefusesBeforeAnyCall()
    {
        using var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.GetStatusAsync(" ", CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A billing request unknown under the token of the mode but known under the token of the other mode is a mode
    /// mismatch, raised with a clear message that holds no token.
    /// </summary>
    /// <param name="mode">The configured mode.</param>
    /// <param name="modeToken">The token of the configured mode.</param>
    /// <param name="otherToken">The token of the other mode.</param>
    /// <param name="otherMode">The name of the other mode.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("sandbox", GatewayHarness.SandboxToken, GatewayHarness.LiveToken, "live")]
    [InlineData("live", GatewayHarness.LiveToken, GatewayHarness.SandboxToken, "sandbox")]
    public async Task GetStatusAsync_BillingRequestInTheOtherMode_RaisesModeMismatch(
        string mode, string modeToken, string otherToken, string otherMode)
    {
        using var harness = new GatewayHarness(new Dictionary<string, string?> { [GoCardlessConfigKeys.Mode] = mode });
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            HttpStatusCode.NotFound,
            GoCardlessSamples.ResourceNotFoundError,
            modeToken);
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            HttpStatusCode.OK,
            GoCardlessSamples.BillingRequest("fulfilled"),
            otherToken);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => StatusAsync(harness));

        Assert.Contains(otherMode + " mode", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(modeToken, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(otherToken, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// When the look under the other mode's token is itself refused (bad token, rate limit, outage), that is raised:
    /// the question was not answered, so the payment is not declined.
    /// </summary>
    /// <param name="status">The HTTP status of the answer under the other token.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task GetStatusAsync_OtherModeLookupRefused_Raises(HttpStatusCode status)
    {
        using var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            HttpStatusCode.NotFound,
            GoCardlessSamples.ResourceNotFoundError,
            GatewayHarness.SandboxToken);
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            status,
            GoCardlessSamples.Error("invalid_api_usage", "refused"),
            GatewayHarness.LiveToken);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => StatusAsync(harness));

        Assert.Equal(status, ex.HttpStatus);
    }

    /// <summary>
    /// When the look under the other mode's token times out or cannot reach GoCardless, that is raised: the question
    /// was not answered, so the payment is not declined.
    /// </summary>
    /// <param name="kind">The name of the kind of failure.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(nameof(GoCardlessFailureKind.Timeout))]
    [InlineData(nameof(GoCardlessFailureKind.Transport))]
    public async Task GetStatusAsync_OtherModeLookupTimeoutOrTransportFailure_Raises(string kind)
    {
        var expected = Enum.Parse<GoCardlessFailureKind>(kind);
        using var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            HttpStatusCode.NotFound,
            GoCardlessSamples.ResourceNotFoundError,
            GatewayHarness.SandboxToken);
        harness.Handler.Interrupt(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            FakeInterruptions.Of(expected),
            GatewayHarness.LiveToken);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => StatusAsync(harness));

        Assert.Equal(expected, ex.Kind);
        Assert.Equal(2, harness.Handler.Requests.Count);
    }

    /// <summary>A bare 404 under the other mode's token is not an answer to the question, so it is raised.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_OtherModeBareNotFound_Raises()
    {
        using var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            HttpStatusCode.NotFound,
            GoCardlessSamples.ResourceNotFoundError,
            GatewayHarness.SandboxToken);
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            HttpStatusCode.NotFound,
            string.Empty,
            GatewayHarness.LiveToken);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => StatusAsync(harness));

        Assert.Equal(HttpStatusCode.NotFound, ex.HttpStatus);
        Assert.False(ex.IsResourceNotFound);
    }

    /// <summary>
    /// A billing request unknown under both tokens, or with no token saved for the other mode, is declined.
    /// </summary>
    /// <param name="otherTokenIsSaved">Whether the live token is saved.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetStatusAsync_UnknownInEveryMode_ReportsDeclined(bool otherTokenIsSaved)
    {
        var liveToken = otherTokenIsSaved ? GatewayHarness.LiveToken : null;
        using var harness = new GatewayHarness(
            new Dictionary<string, string?> { [GoCardlessConfigKeys.LiveAccessToken] = liveToken });
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            HttpStatusCode.NotFound,
            GoCardlessSamples.ResourceNotFoundError);

        var status = await StatusAsync(harness);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Equal(otherTokenIsSaved ? 2 : 1, harness.Handler.Requests.Count);
    }
}
