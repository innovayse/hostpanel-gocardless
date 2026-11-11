using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions.Enums;
using Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Infrastructure;

/// <summary>
/// The low-level client: authentication, the hosts, the bodies it sends, parsing of answers, what failures reveal, and
/// how a timeout, a broken connection and a cancellation by the caller are told apart.
/// </summary>
public sealed class GoCardlessApiClientTests
{
    /// <summary>The currency every create call of these tests uses.</summary>
    private static readonly GoCardlessCurrency Euro = new("EUR", "978");

    /// <summary>A payment instruction the host would send.</summary>
    private static readonly PaymentInstruction Instruction =
        new("INV-1", 1050, "https://shop.example.test/back", "Invoice 1", "nl");

    /// <summary>Builds a client against a fake GoCardless.</summary>
    /// <param name="handler">The handler that stands in for GoCardless.</param>
    /// <param name="mode">The environment of the client.</param>
    /// <param name="logger">The logger the client writes to; a silent one when omitted.</param>
    /// <param name="time">The clock the request timeout runs on; the system clock when omitted.</param>
    /// <returns>The client.</returns>
    private static GoCardlessApiClient CreateClient(
        HttpMessageHandler handler,
        GoCardlessMode mode = GoCardlessMode.Sandbox,
        ILogger? logger = null,
        TimeProvider? time = null)
    {
        return new GoCardlessApiClient(
            new HttpClient(handler),
            mode,
            GatewayHarness.SandboxToken,
            logger ?? NullLogger.Instance,
            time ?? TimeProvider.System);
    }

    /// <summary>Asks a client for the sample billing request.</summary>
    /// <param name="client">The client.</param>
    /// <returns>The billing request.</returns>
    private static Task<GoCardlessBillingRequest> GetSampleAsync(GoCardlessApiClient client)
    {
        return client.GetBillingRequestAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);
    }

    /// <summary>
    /// Every call carries the token as a bearer token, the API version, and goes to the host of the environment.
    /// </summary>
    /// <param name="live">Whether the client is for the live environment; otherwise it is for the sandbox.</param>
    /// <param name="host">The host the call must reach.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(false, "api-sandbox.gocardless.com")]
    [InlineData(true, "api.gocardless.com")]
    public async Task GetBillingRequestAsync_Environment_AuthenticatesAndNamesTheApiVersion(bool live, string host)
    {
        var handler = new FakeHttpMessageHandler();
        var answer = GoCardlessSamples.BillingRequest("pending", null);
        handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, answer);

        await GetSampleAsync(CreateClient(handler, live ? GoCardlessMode.Live : GoCardlessMode.Sandbox));

        var request = Assert.Single(handler.Requests);
        Assert.Equal(host, request.Host);
        Assert.Equal("Bearer " + GatewayHarness.SandboxToken, request.Headers["Authorization"]);
        Assert.Equal("2015-07-06", request.Headers["GoCardless-Version"]);
        Assert.Contains("application/json", request.Headers["Accept"], StringComparison.Ordinal);
        Assert.False(request.Headers.ContainsKey("Idempotency-Key"));
    }

    /// <summary>
    /// A billing request answer is read into the plugin's own billing request, with the payment it created.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetBillingRequestAsync_Fulfilled_ReadsTheBillingRequest()
    {
        var handler = new FakeHttpMessageHandler();
        var answer = GoCardlessSamples.BillingRequest("fulfilled");
        handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, answer);

        var billingRequest = await GetSampleAsync(CreateClient(handler));

        Assert.Equal(GoCardlessSamples.BillingRequestId, billingRequest.Id);
        Assert.Equal("fulfilled", billingRequest.Status);
        Assert.Equal(GoCardlessSamples.PaymentId, billingRequest.PaymentId);
    }

    /// <summary>
    /// A payment answer is read into the plugin's own payment, with the amounts as numbers of minor units.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_Confirmed_ReadsThePayment()
    {
        var handler = new FakeHttpMessageHandler();
        var answer = GoCardlessSamples.Payment("confirmed", "1050", "EUR", "300");
        handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentPath, HttpStatusCode.OK, answer);

        var payment = await CreateClient(handler).GetPaymentAsync(GoCardlessSamples.PaymentId, CancellationToken.None);

        Assert.Equal(GoCardlessSamples.PaymentId, payment.Id);
        Assert.Equal("confirmed", payment.Status);
        Assert.Equal(1050, payment.Amount);
        Assert.Equal(300, payment.AmountRefunded);
        Assert.Equal("EUR", payment.CurrencyCode);
    }

    /// <summary>A payment amount that is not a whole number is an unreadable answer, never rounded.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_AmountNotAWholeNumber_RaisesUnreadableBody()
    {
        var handler = new FakeHttpMessageHandler();
        var answer = GoCardlessSamples.Payment("confirmed", "10.5");
        handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentPath, HttpStatusCode.OK, answer);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => CreateClient(handler).GetPaymentAsync(GoCardlessSamples.PaymentId, CancellationToken.None));

        Assert.Equal(GoCardlessFailureKind.UnreadableBody, ex.Kind);
        Assert.Null(ex.HttpStatus);
    }

    /// <summary>An id is escaped, so it can never change the path of the call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_IdWithASlash_EscapesIt()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, "/payments/PM_a%2Fb", HttpStatusCode.OK, GoCardlessSamples.Payment("confirmed"));

        await CreateClient(handler).GetPaymentAsync("PM_a/b", CancellationToken.None);

        Assert.Equal("/payments/PM_a%2Fb", Assert.Single(handler.Requests).Path);
    }

    /// <summary>
    /// The create call wraps the payment request under the plural name, sends the key, and sends neither a language nor
    /// a webhook for the payer.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateBillingRequestAsync_ValidInstruction_SendsTheRequestAndTheKey()
    {
        var handler = new FakeHttpMessageHandler();
        var answer = GoCardlessSamples.BillingRequest("pending", null);
        handler.Reply(HttpMethod.Post, GoCardlessSamples.BillingRequestsPath, HttpStatusCode.Created, answer);

        var billingRequest = await CreateClient(handler).CreateBillingRequestAsync(
            Instruction, Euro, false, "key-1", CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("key-1", request.Headers["Idempotency-Key"]);
        var body = JsonDocument.Parse(request.Body).RootElement.GetProperty("billing_requests");
        Assert.Equal(1050, body.GetProperty("payment_request").GetProperty("amount").GetInt32());
        Assert.Equal("EUR", body.GetProperty("payment_request").GetProperty("currency").GetString());
        Assert.False(body.GetProperty("fallback_enabled").GetBoolean());
        Assert.DoesNotContain("language", request.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("webhook", request.Body, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(GoCardlessSamples.BillingRequestId, billingRequest.Id);
    }

    /// <summary>A create call that meets its own earlier billing request fetches that billing request.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateBillingRequestAsync_IdempotencyConflict_FetchesTheEarlierBillingRequest()
    {
        var handler = new FakeHttpMessageHandler();
        var conflict = GoCardlessSamples.Error(
            "invalid_state", GoCardlessErrorCodes.IdempotentCreationConflict, GoCardlessSamples.BillingRequestId);
        handler.Reply(HttpMethod.Post, GoCardlessSamples.BillingRequestsPath, HttpStatusCode.Conflict, conflict);
        var earlier = GoCardlessSamples.BillingRequest("pending", null);
        handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, earlier);

        var billingRequest = await CreateClient(handler).CreateBillingRequestAsync(
            Instruction, Euro, true, "key-1", CancellationToken.None);

        Assert.Equal(GoCardlessSamples.BillingRequestId, billingRequest.Id);
        Assert.Equal(1, handler.Count(HttpMethod.Get, GoCardlessSamples.BillingRequestPath));
    }

    /// <summary>An idempotency conflict that names no resource is raised, since there is nothing to fetch.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateBillingRequestAsync_ConflictNamingNoResource_Raises()
    {
        var handler = new FakeHttpMessageHandler();
        var conflict = GoCardlessSamples.Error("invalid_state", GoCardlessErrorCodes.IdempotentCreationConflict);
        handler.Reply(HttpMethod.Post, GoCardlessSamples.BillingRequestsPath, HttpStatusCode.Conflict, conflict);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => CreateClient(handler).CreateBillingRequestAsync(
                Instruction, Euro, true, "key-1", CancellationToken.None));

        Assert.Null(ex.IdempotentConflictResourceId);
    }

    /// <summary>
    /// The flow call names the billing request, sends the payer back to the return address, and takes no key.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateFlowAsync_ValidRequest_SendsTheBillingRequestAndReadsTheHostedPage()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, GoCardlessSamples.FlowsPath, HttpStatusCode.Created, GoCardlessSamples.Flow());

        var hostedPage = await CreateClient(handler).CreateFlowAsync(
            GoCardlessSamples.BillingRequestId, "https://shop.example.test/back", CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.False(request.Headers.ContainsKey("Idempotency-Key"));
        Assert.Equal(GoCardlessSamples.SandboxHostedPage, hostedPage);
        var body = JsonDocument.Parse(request.Body).RootElement.GetProperty("billing_request_flows");
        Assert.Equal("https://shop.example.test/back", body.GetProperty("redirect_uri").GetString());
        Assert.Equal(
            GoCardlessSamples.BillingRequestId, body.GetProperty("links").GetProperty("billing_request").GetString());
    }

    /// <summary>
    /// The refund list is read with the host ids of its metadata; a refund without the member has none.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListRefundsAsync_RefundsWithMetadata_ReadsTheHostIds()
    {
        var handler = new FakeHttpMessageHandler();
        var list = GoCardlessSamples.RefundList(
            GoCardlessSamples.RefundObject("paid", "host-1"), GoCardlessSamples.RefundObject(
                "paid", null, "RF0000OTHER"));
        handler.Reply(HttpMethod.Get, GoCardlessSamples.RefundsPath, HttpStatusCode.OK, list);

        var page = await CreateClient(handler).ListRefundsAsync(GoCardlessSamples.PaymentId, CancellationToken.None);

        Assert.Equal(2, page.Refunds.Count);
        Assert.Equal("host-1", page.Refunds[0].HostRefundId);
        Assert.Null(page.Refunds[1].HostRefundId);
        Assert.False(page.HasMore);
    }

    /// <summary>An answer without refunds is an empty list.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListRefundsAsync_NoRefunds_ReturnsAnEmptyList()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, GoCardlessSamples.RefundsPath, HttpStatusCode.OK, GoCardlessSamples.RefundList());

        var page = await CreateClient(handler).ListRefundsAsync(GoCardlessSamples.PaymentId, CancellationToken.None);

        Assert.Empty(page.Refunds);
        Assert.False(page.HasMore);
    }

    /// <summary>A refund list with a cursor for a next page says there are more refunds than the page holds.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListRefundsAsync_NextCursor_ReportsThatMoreRefundsExist()
    {
        var handler = new FakeHttpMessageHandler();
        var list = GoCardlessSamples.RefundListWithNextPage(GoCardlessSamples.RefundObject("paid"));
        handler.Reply(HttpMethod.Get, GoCardlessSamples.RefundsPath, HttpStatusCode.OK, list);

        var page = await CreateClient(handler).ListRefundsAsync(GoCardlessSamples.PaymentId, CancellationToken.None);

        Assert.True(page.HasMore);
    }

    /// <summary>
    /// A refusal is raised with the kind, the status and the error codes, and neither the token nor the free text of
    /// the refusal ever appears in the exception.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetBillingRequestAsync_Refusal_ReportsWithoutTheTokenOrTheMessage()
    {
        var handler = new FakeHttpMessageHandler();
        var refusal = GoCardlessSamples.Error("invalid_api_usage", "access_token_not_found");
        handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.Unauthorized, refusal);
        var logger = new RecordingLogger<GoCardlessApiClient>();

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => GetSampleAsync(CreateClient(handler, logger: logger)));

        Assert.Equal(GoCardlessFailureKind.VendorError, ex.Kind);
        Assert.Equal(HttpStatusCode.Unauthorized, ex.HttpStatus);
        Assert.Equal("invalid_api_usage", ex.ErrorType);
        Assert.Equal("access_token_not_found", ex.Reason);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(GoCardlessSamples.Message, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(
            logger.Entries, entry => entry.Message.Contains(GoCardlessSamples.Message, StringComparison.Ordinal));
    }

    /// <summary>
    /// An error type or reason that does not have the shape of a code (upper case, spaces, a line break, too long) is
    /// left out of the exception and of the log.
    /// </summary>
    /// <param name="code">The code GoCardless sent.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("Invalid_Api_Usage")]
    [InlineData("free text with spaces")]
    [InlineData("line\nbreak")]
    [InlineData("secret-token_123")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task GetBillingRequestAsync_ErrorCodeOfAnotherShape_IsLeftOutOfTheMessageAndTheLog(string code)
    {
        var handler = new FakeHttpMessageHandler();
        var body = new JsonObject
        {
            ["error"] = new JsonObject
            {
                ["type"] = code,
                ["errors"] = new JsonArray(new JsonObject { ["reason"] = code }),
            },
        }.ToJsonString();
        handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.BadRequest, body);
        var logger = new RecordingLogger<GoCardlessApiClient>();

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => GetSampleAsync(CreateClient(handler, logger: logger)));

        Assert.Null(ex.ErrorType);
        Assert.Null(ex.Reason);
        Assert.DoesNotContain(code, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(logger.Entries, entry => entry.Message.Contains(code, StringComparison.Ordinal));
    }

    /// <summary>An error page that is not JSON still raises the failure with the status alone.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetBillingRequestAsync_ErrorPageNotJson_RaisesWithTheStatusAlone()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            HttpStatusCode.BadGateway,
            "<html>bad gateway</html>");

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => GetSampleAsync(CreateClient(handler)));

        Assert.Equal(HttpStatusCode.BadGateway, ex.HttpStatus);
        Assert.Null(ex.ErrorType);
        Assert.Null(ex.Reason);
    }

    /// <summary>
    /// A success answer that is not the promised JSON is a failure of its own kind, not an empty billing request.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetBillingRequestAsync_BodyNotJson_RaisesUnreadableBody()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, "not json");

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => GetSampleAsync(CreateClient(handler)));

        Assert.Equal(GoCardlessFailureKind.UnreadableBody, ex.Kind);
        Assert.Null(ex.HttpStatus);
    }

    /// <summary>
    /// A broken connection is a transport failure, with a warning that names the exception type only.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetBillingRequestAsync_BrokenConnection_RaisesTransportAndWarns()
    {
        var handler = new FaultingHttpMessageHandler(_ => new HttpRequestException(FakeInterruptions.ConnectionDetail));
        var logger = new RecordingLogger<GoCardlessApiClient>();

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => GetSampleAsync(CreateClient(handler, logger: logger)));

        Assert.Equal(GoCardlessFailureKind.Transport, ex.Kind);
        var warning = Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains(nameof(HttpRequestException), warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeInterruptions.ConnectionDetail, warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeInterruptions.ConnectionDetail, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A call GoCardless leaves unanswered for thirty seconds on the client's clock is raised as a timeout failure,
    /// with a warning that names the operation.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetBillingRequestAsync_NoAnswerForThirtySeconds_RaisesTimeoutAndWarns()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Interrupt(
            HttpMethod.Get, GoCardlessSamples.BillingRequestPath, ct => Task.Delay(Timeout.InfiniteTimeSpan, ct));
        var logger = new RecordingLogger<GoCardlessApiClient>();
        var time = new FakeTimeProvider();
        var pending = GetSampleAsync(CreateClient(handler, logger: logger, time: time));

        time.Advance(TimeSpan.FromSeconds(30));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => pending);
        Assert.Equal(GoCardlessFailureKind.Timeout, ex.Kind);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
        var warning = Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains("timed out", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A call that has waited less than thirty seconds on the client's clock is still waiting, and one more second
    /// makes it a timeout.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetBillingRequestAsync_NoAnswerYetBeforeThirtySeconds_KeepsWaiting()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Interrupt(
            HttpMethod.Get, GoCardlessSamples.BillingRequestPath, ct => Task.Delay(Timeout.InfiniteTimeSpan, ct));
        var time = new FakeTimeProvider();
        var pending = GetSampleAsync(CreateClient(handler, time: time));

        time.Advance(TimeSpan.FromSeconds(29));

        Assert.False(pending.IsCompleted);
        time.Advance(TimeSpan.FromSeconds(1));
        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => pending);
        Assert.Equal(GoCardlessFailureKind.Timeout, ex.Kind);
    }

    /// <summary>
    /// A cancellation the caller asked for stays a cancellation: it is not turned into a failure and not logged.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetBillingRequestAsync_CancelledByTheCaller_StaysACancellation()
    {
        var handler = new FaultingHttpMessageHandler(token => new OperationCanceledException(token));
        var logger = new RecordingLogger<GoCardlessApiClient>();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateClient(handler, logger: logger).GetBillingRequestAsync(
                GoCardlessSamples.BillingRequestId, cancelled.Token));

        Assert.Empty(logger.Entries);
    }

    /// <summary>
    /// An answer longer than the limit is refused whatever its status and whether or not it announces its length. The
    /// body is otherwise a good billing request, so only its size can make the client refuse it.
    /// </summary>
    /// <param name="status">The HTTP status of the oversized answer.</param>
    /// <param name="announcesLength">Whether the answer announces the length of its body.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.OK, false)]
    [InlineData(HttpStatusCode.InternalServerError, true)]
    [InlineData(HttpStatusCode.InternalServerError, false)]
    public async Task GetBillingRequestAsync_AnswerOverTheLimit_RaisesUnreadableBody(
        HttpStatusCode status, bool announcesLength)
    {
        var handler = new FakeHttpMessageHandler();
        var body = GoCardlessSamples.PadTo(
            GoCardlessSamples.BillingRequest("pending"), GoCardlessApiClient.MaxResponseBytes + 1);
        handler.ReplyWith(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            new FakeReply(status, body, AnnouncesLength: announcesLength));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => GetSampleAsync(CreateClient(handler)));

        Assert.Equal(GoCardlessFailureKind.UnreadableBody, ex.Kind);
        Assert.Equal(status, ex.HttpStatus);
    }

    /// <summary>An answer exactly as long as the limit is still read, whether or not it announces its length.</summary>
    /// <param name="announcesLength">Whether the answer announces the length of its body.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetBillingRequestAsync_AnswerAtTheLimit_IsRead(bool announcesLength)
    {
        var handler = new FakeHttpMessageHandler();
        var body = GoCardlessSamples.PadTo(
            GoCardlessSamples.BillingRequest("pending"), GoCardlessApiClient.MaxResponseBytes);
        Assert.Equal(GoCardlessApiClient.MaxResponseBytes, body.Length);
        handler.ReplyWith(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            new FakeReply(HttpStatusCode.OK, body, AnnouncesLength: announcesLength));

        var billingRequest = await GetSampleAsync(CreateClient(handler));

        Assert.Equal(GoCardlessSamples.BillingRequestId, billingRequest.Id);
    }

    /// <summary>
    /// An answer that says it came from another host, as after a redirect, or over plain http, is never read or
    /// believed, though its body is a good billing request.
    /// </summary>
    /// <param name="finalAddress">The address the answer says it came from.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("https://evil.example.test/billing_requests/BRQ0000SYNTHETIC1")]
    [InlineData("https://api-sandbox.gocardless.com.evil.example.test/billing_requests/BRQ0000SYNTHETIC1")]
    [InlineData("https://api.gocardless.com/billing_requests/BRQ0000SYNTHETIC1")]
    [InlineData("http://api-sandbox.gocardless.com/billing_requests/BRQ0000SYNTHETIC1")]
    public async Task GetBillingRequestAsync_AnswerFromAnotherAddress_RaisesRedirectedAway(string finalAddress)
    {
        var handler = new FakeHttpMessageHandler();
        var logger = new RecordingLogger<GoCardlessApiClient>();
        handler.ReplyWith(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            new FakeReply(
                HttpStatusCode.OK, GoCardlessSamples.BillingRequest("pending"), FinalUri: new Uri(finalAddress)));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => GetSampleAsync(CreateClient(handler, logger: logger)));

        Assert.Equal(GoCardlessFailureKind.RedirectedAway, ex.Kind);
        Assert.Equal(HttpStatusCode.OK, ex.HttpStatus);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
        Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Warning);
    }

    /// <summary>An answer that does not say which request it answers cannot be vouched for, so it is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetBillingRequestAsync_AnswerWithoutItsRequest_RaisesRedirectedAway()
    {
        var handler = new FakeHttpMessageHandler();
        handler.ReplyWith(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            new FakeReply(HttpStatusCode.OK, GoCardlessSamples.BillingRequest("pending"), KnowsItsRequest: false));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => GetSampleAsync(CreateClient(handler)));

        Assert.Equal(GoCardlessFailureKind.RedirectedAway, ex.Kind);
    }

    /// <summary>A client cannot be built without a token.</summary>
    [Fact]
    public void Constructor_BlankToken_Refuses()
    {
        Assert.Throws<ArgumentException>(
            () => new GoCardlessApiClient(
                new HttpClient(new FakeHttpMessageHandler()),
                GoCardlessMode.Sandbox,
                " ",
                NullLogger.Instance,
                TimeProvider.System));
    }

    /// <summary>A mode that is not defined has no host, so a client for it cannot send anything.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetBillingRequestAsync_UndefinedMode_RefusesBeforeAnyCall()
    {
        var handler = new FakeHttpMessageHandler();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => GetSampleAsync(CreateClient(handler, (GoCardlessMode)0)));

        Assert.Empty(handler.Requests);
    }
}
