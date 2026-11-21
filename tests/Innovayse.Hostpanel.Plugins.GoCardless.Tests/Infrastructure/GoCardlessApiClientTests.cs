using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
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
public sealed class GoCardlessApiClientTests : IDisposable
{
    /// <summary>The currency every create call of these tests uses.</summary>
    private static readonly GoCardlessCurrency Euro = new("EUR", "978");

    /// <summary>A payment instruction the host would send.</summary>
    private static readonly PaymentInstruction Instruction =
        new("INV-1", 1050, "https://shop.example.test/back", "Invoice 1", "nl");

    /// <summary>The HTTP clients the test built, which own their handlers and are disposed with the test.</summary>
    private readonly List<HttpClient> _httpClients = [];

    /// <summary>Disposes every HTTP client the test built, and with them the fake handlers.</summary>
    public void Dispose()
    {
        foreach (var http in _httpClients)
        {
            http.Dispose();
        }
    }

    /// <summary>Builds a client against a fake GoCardless.</summary>
    /// <param name="handler">The handler that stands in for GoCardless.</param>
    /// <param name="mode">The environment of the client.</param>
    /// <param name="logger">The logger the client writes to; a silent one when omitted.</param>
    /// <param name="time">The clock the request timeout runs on; the system clock when omitted.</param>
    /// <returns>The client.</returns>
    private GoCardlessApiClient CreateClient(
        HttpMessageHandler handler,
        GoCardlessMode mode = GoCardlessMode.Sandbox,
        ILogger? logger = null,
        TimeProvider? time = null)
    {
        var http = new HttpClient(handler);
        _httpClients.Add(http);
        return new GoCardlessApiClient(
            http,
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
            GoCardlessSamples.BillingRequestId,
            "https://shop.example.test/back",
            GoCardlessPrefill.None,
            CancellationToken.None);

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
        Assert.Equal(GoCardlessFailureKind.ServerError, ex.Kind);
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
        var handler = new FakeHttpMessageHandler();
        handler.Interrupt(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            FakeInterruptions.Of(GoCardlessFailureKind.Transport));
        var logger = new RecordingLogger<GoCardlessApiClient>();

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => GetSampleAsync(CreateClient(handler, logger: logger)));

        Assert.Equal(GoCardlessFailureKind.Transport, ex.Kind);
        var warning = Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains(nameof(PluginHttpFault.Transport), warning.Message, StringComparison.Ordinal);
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
        var handler = new FakeHttpMessageHandler();
        handler.Interrupt(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, FakeInterruptions.Cancelled);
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

    /// <summary>
    /// A connection that breaks while the body is read, after the headers have arrived, is a transport failure like one
    /// before them: no inner exception, and a warning that names the exception type only.
    /// </summary>
    /// <param name="status">The HTTP status of the answer whose body breaks.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task GetBillingRequestAsync_BodyReadBreaks_RaisesTransportAndWarns(HttpStatusCode status)
    {
        var handler = new FakeHttpMessageHandler();
        handler.ReplyWith(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            new FakeReply(status, string.Empty, BodyReadFails: true));
        var logger = new RecordingLogger<GoCardlessApiClient>();

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => GetSampleAsync(CreateClient(handler, logger: logger)));

        Assert.Equal(GoCardlessFailureKind.Transport, ex.Kind);
        Assert.Null(ex.InnerException);
        Assert.Null(ex.HttpStatus);
        var warning = Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains(nameof(PluginHttpFault.Transport), warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeInterruptions.ConnectionDetail, warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeInterruptions.ConnectionDetail, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>A refund create whose answer body breaks while it is read is a transport failure too.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateRefundAsync_BodyReadBreaks_RaisesTransportWithoutAnInnerException()
    {
        var handler = new FakeHttpMessageHandler();
        handler.ReplyWith(
            HttpMethod.Post,
            GoCardlessSamples.RefundsPath,
            new FakeReply(HttpStatusCode.Created, string.Empty, BodyReadFails: true));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => CreateClient(handler).CreateRefundAsync(
                GoCardlessSamples.PaymentId, 400, 700, "host-1", "key-1", CancellationToken.None));

        Assert.Equal(GoCardlessFailureKind.Transport, ex.Kind);
        Assert.Null(ex.InnerException);
        Assert.DoesNotContain(FakeInterruptions.ConnectionDetail, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A failure status is told apart by its kind: 429 is rate limited, 5xx is a server error, and any other refusal
    /// is a vendor error. The status stays on the exception whatever the kind.
    /// </summary>
    /// <param name="status">The HTTP status of the failure answer.</param>
    /// <param name="kind">The name of the kind the status must raise.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest, nameof(GoCardlessFailureKind.VendorError))]
    [InlineData(HttpStatusCode.Unauthorized, nameof(GoCardlessFailureKind.VendorError))]
    [InlineData(HttpStatusCode.NotFound, nameof(GoCardlessFailureKind.VendorError))]
    [InlineData(HttpStatusCode.Conflict, nameof(GoCardlessFailureKind.VendorError))]
    [InlineData(HttpStatusCode.UnprocessableEntity, nameof(GoCardlessFailureKind.VendorError))]
    [InlineData(HttpStatusCode.TooManyRequests, nameof(GoCardlessFailureKind.RateLimited))]
    [InlineData(HttpStatusCode.InternalServerError, nameof(GoCardlessFailureKind.ServerError))]
    [InlineData(HttpStatusCode.BadGateway, nameof(GoCardlessFailureKind.ServerError))]
    [InlineData(HttpStatusCode.ServiceUnavailable, nameof(GoCardlessFailureKind.ServerError))]
    [InlineData(HttpStatusCode.GatewayTimeout, nameof(GoCardlessFailureKind.ServerError))]
    public async Task GetBillingRequestAsync_FailureStatus_RaisesItsKind(HttpStatusCode status, string kind)
    {
        var handler = new FakeHttpMessageHandler();
        var refusal = GoCardlessSamples.Error("invalid_api_usage", "refused");
        handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, status, refusal);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => GetSampleAsync(CreateClient(handler)));

        Assert.Equal(Enum.Parse<GoCardlessFailureKind>(kind), ex.Kind);
        Assert.Equal(status, ex.HttpStatus);
        Assert.Equal("refused", ex.Reason);
    }

    /// <summary>
    /// The member names of an answer are matched exactly: the wire names are pinned by the wire records, so a member
    /// that differs in case is not read.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetBillingRequestAsync_MembersOfAnotherCase_AreNotRead()
    {
        var handler = new FakeHttpMessageHandler();
        var answer = "{\"billing_requests\":{\"ID\":\"BRQ0000SYNTHETIC1\",\"STATUS\":\"fulfilled\"}}";
        handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, answer);

        var billingRequest = await GetSampleAsync(CreateClient(handler));

        Assert.Null(billingRequest.Id);
        Assert.Null(billingRequest.Status);
    }

    /// <summary>The create-billing-request body is written with exactly the wire names and shape.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateBillingRequestAsync_ValidInstruction_WritesTheWireNames()
    {
        var handler = new FakeHttpMessageHandler();
        var answer = GoCardlessSamples.BillingRequest("pending", null);
        handler.Reply(HttpMethod.Post, GoCardlessSamples.BillingRequestsPath, HttpStatusCode.Created, answer);

        await CreateClient(handler).CreateBillingRequestAsync(
            Instruction, Euro, false, "key-1", CancellationToken.None);

        Assert.Equal(
            "{\"billing_requests\":{\"payment_request\":{\"amount\":1050,\"currency\":\"EUR\","
            + "\"description\":\"Invoice 1\"},\"fallback_enabled\":false,\"metadata\":{\"orderNumber\":\"INV-1\"}}}",
            Assert.Single(handler.Requests).Body);
    }

    /// <summary>The create-flow body is written with exactly the wire names and shape.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateFlowAsync_ValidRequest_WritesTheWireNames()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, GoCardlessSamples.FlowsPath, HttpStatusCode.Created, GoCardlessSamples.Flow());

        await CreateClient(handler).CreateFlowAsync(
            GoCardlessSamples.BillingRequestId,
            "https://shop.example.test/back",
            GoCardlessPrefill.None,
            CancellationToken.None);

        Assert.Equal(
            "{\"billing_request_flows\":{\"redirect_uri\":\"https://shop.example.test/back\","
            + "\"exit_uri\":\"https://shop.example.test/back\",\"links\":{\"billing_request\":\"BRQ0000SYNTHETIC1\"}}}",
            Assert.Single(handler.Requests).Body);
    }

    /// <summary>A prefilled flow writes the language and the customer's e-mail address with the wire names.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateFlowAsync_Prefill_WritesTheLanguageAndTheEmail()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, GoCardlessSamples.FlowsPath, HttpStatusCode.Created, GoCardlessSamples.Flow());

        await CreateClient(handler).CreateFlowAsync(
            GoCardlessSamples.BillingRequestId,
            "https://shop.example.test/back",
            new GoCardlessPrefill("payer@example.test", "de"),
            CancellationToken.None);

        Assert.Equal(
            "{\"billing_request_flows\":{\"redirect_uri\":\"https://shop.example.test/back\","
            + "\"exit_uri\":\"https://shop.example.test/back\",\"links\":{\"billing_request\":\"BRQ0000SYNTHETIC1\"},"
            + "\"language\":\"de\",\"prefilled_customer\":{\"email\":\"payer@example.test\"}}}",
            Assert.Single(handler.Requests).Body);
    }

    /// <summary>A prefill with every customer detail writes each one under its wire name, and only those known.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateFlowAsync_PrefillWithTheNameCountryAndPhone_WritesThemInTheCustomer()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, GoCardlessSamples.FlowsPath, HttpStatusCode.Created, GoCardlessSamples.Flow());

        await CreateClient(handler).CreateFlowAsync(
            GoCardlessSamples.BillingRequestId,
            "https://shop.example.test/back",
            new GoCardlessPrefill(null, null, "Ada", "Lovelace", "GB", "+441234567890"),
            CancellationToken.None);

        // Compared as JSON, not as text: the serializer may escape the plus sign of the phone number.
        var expected = JsonNode.Parse(
            "{\"billing_request_flows\":{\"redirect_uri\":\"https://shop.example.test/back\","
            + "\"exit_uri\":\"https://shop.example.test/back\",\"links\":{\"billing_request\":\"BRQ0000SYNTHETIC1\"},"
            + "\"prefilled_customer\":{\"given_name\":\"Ada\",\"family_name\":\"Lovelace\","
            + "\"country_code\":\"GB\",\"phone_number\":\"+441234567890\"}}}");
        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(Assert.Single(handler.Requests).Body)));
    }

    /// <summary>A payment that saves its method writes the mandate request and the customer link after the payment.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateBillingRequestAsync_SavePaymentMethod_WritesTheMandateRequestAndTheCustomerLink()
    {
        var handler = new FakeHttpMessageHandler();
        var created = GoCardlessSamples.BillingRequest("pending", null);
        handler.Reply(HttpMethod.Post, GoCardlessSamples.BillingRequestsPath, HttpStatusCode.Created, created);

        await CreateClient(handler).CreateBillingRequestAsync(
            Instruction with { SavePaymentMethod = true, CustomerRef = GoCardlessSamples.CustomerId },
            Euro,
            false,
            "key-1",
            CancellationToken.None);

        Assert.Equal(
            "{\"billing_requests\":{\"payment_request\":{\"amount\":1050,\"currency\":\"EUR\","
            + "\"description\":\"Invoice 1\"},\"fallback_enabled\":false,\"metadata\":{\"orderNumber\":\"INV-1\"},"
            + "\"mandate_request\":{\"currency\":\"EUR\"},\"links\":{\"customer\":\"CU0000SYNTHETIC1\"}}}",
            Assert.Single(handler.Requests).Body);
    }

    /// <summary>
    /// A cancel is sent with the action body, and GoCardless saying the resource can no longer be cancelled is an answer
    /// of false, while any other refusal is raised.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelMandateAsync_Refusals_AreAnAnswerOnlyWhenTheStateForbidsIt()
    {
        var handler = new FakeHttpMessageHandler();
        var path = GoCardlessSamples.MandateCancelPath;
        handler.Reply(HttpMethod.Post, path, HttpStatusCode.OK, GoCardlessSamples.Mandate("cancelled"));
        handler.Reply(
            HttpMethod.Post, path, HttpStatusCode.UnprocessableEntity, GoCardlessSamples.Error("invalid_state"));
        handler.Reply(
            HttpMethod.Post, path, HttpStatusCode.Forbidden, GoCardlessSamples.Error("invalid_api_usage"));
        var client = CreateClient(handler);

        Assert.True(await client.CancelMandateAsync(GoCardlessSamples.MandateId, CancellationToken.None));
        Assert.False(await client.CancelMandateAsync(GoCardlessSamples.MandateId, CancellationToken.None));
        var failure = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => client.CancelMandateAsync(GoCardlessSamples.MandateId, CancellationToken.None));

        Assert.Equal(HttpStatusCode.Forbidden, failure.HttpStatus);
        Assert.Equal("{\"data\":{}}", handler.Requests[0].Body);
    }

    /// <summary>
    /// A mandate payment that meets an idempotency conflict is not read as invalid, and an invalid one is not read as a
    /// conflict: each takes its own way.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateMandatePaymentAsync_InvalidAndConflict_TakeTheirOwnWays()
    {
        var invalid = new FakeHttpMessageHandler();
        invalid.Reply(
            HttpMethod.Post,
            GoCardlessSamples.PaymentsPath,
            HttpStatusCode.UnprocessableEntity,
            GoCardlessSamples.Error("validation_failed", "mandate_is_inactive"));
        var conflict = new FakeHttpMessageHandler();
        conflict.Reply(
            HttpMethod.Post,
            GoCardlessSamples.PaymentsPath,
            HttpStatusCode.Conflict,
            GoCardlessSamples.Error("invalid_api_usage", "idempotent_creation_conflict", GoCardlessSamples.PaymentId));
        conflict.Reply(
            HttpMethod.Get, GoCardlessSamples.PaymentPath, HttpStatusCode.OK, GoCardlessSamples.Payment("submitted"));

        var refused = await CreateClient(invalid).CreateMandatePaymentAsync(
            GoCardlessSamples.MandateId, 1050, Euro, "INV-1", "k", "key-1", CancellationToken.None);
        var earlier = await CreateClient(conflict).CreateMandatePaymentAsync(
            GoCardlessSamples.MandateId, 1050, Euro, "INV-1", "k", "key-1", CancellationToken.None);

        Assert.Null(refused);
        Assert.Equal(GoCardlessSamples.PaymentId, earlier?.Id);
    }

    /// <summary>The payment list is read with its charge keys and its cursor, and a last page has no cursor.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListPaymentsAsync_Page_ReadsTheChargeKeysAndTheCursor()
    {
        var handler = new FakeHttpMessageHandler();
        var first = GoCardlessSamples.PaymentList("\"C1\"", GoCardlessSamples.PaymentObject("confirmed"));
        var last = GoCardlessSamples.PaymentList("null", GoCardlessSamples.PaymentObject("failed", null, "PM0000B"));
        handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentsPath, HttpStatusCode.OK, first);
        handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentsPath, HttpStatusCode.OK, last);
        var client = CreateClient(handler);

        var page = await client.ListPaymentsAsync(GoCardlessSamples.CustomerId, null, CancellationToken.None);
        var next = await client.ListPaymentsAsync(GoCardlessSamples.CustomerId, "C1", CancellationToken.None);

        Assert.Equal("C1", page.After);
        Assert.Equal(GoCardlessSamples.ChargeKey, Assert.Single(page.Payments).ChargeKey);
        Assert.Null(next.After);
        Assert.Null(Assert.Single(next.Payments).ChargeKey);
        Assert.Contains("after=C1", handler.Requests[1].Query, StringComparison.Ordinal);
    }

    /// <summary>The create-refund body is written with exactly the wire names and shape.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateRefundAsync_ValidRefund_WritesTheWireNamesAndSendsTheKey()
    {
        var handler = new FakeHttpMessageHandler();
        var created = GoCardlessSamples.Refund();
        handler.Reply(HttpMethod.Post, GoCardlessSamples.RefundsPath, HttpStatusCode.Created, created);

        var refund = await CreateClient(handler).CreateRefundAsync(
            GoCardlessSamples.PaymentId, 400, 700, "host-1", "key-1", CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("key-1", request.Headers["Idempotency-Key"]);
        Assert.Equal(
            "{\"refunds\":{\"amount\":400,\"total_amount_confirmation\":700,"
            + "\"links\":{\"payment\":\"PM0000SYNTHETIC1\"},\"metadata\":{\"refundId\":\"host-1\"}}}",
            request.Body);
        Assert.Equal(GoCardlessSamples.RefundId, refund.Id);
    }

    /// <summary>A refund create that meets its own earlier refund fetches that refund.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateRefundAsync_IdempotencyConflict_FetchesTheEarlierRefund()
    {
        var handler = new FakeHttpMessageHandler();
        var conflict = GoCardlessSamples.Error(
            "invalid_state", GoCardlessErrorCodes.IdempotentCreationConflict, GoCardlessSamples.RefundId);
        handler.Reply(HttpMethod.Post, GoCardlessSamples.RefundsPath, HttpStatusCode.Conflict, conflict);
        var earlier = GoCardlessSamples.Refund("paid", "host-1");
        handler.Reply(HttpMethod.Get, GoCardlessSamples.RefundPath, HttpStatusCode.OK, earlier);

        var refund = await CreateClient(handler).CreateRefundAsync(
            GoCardlessSamples.PaymentId, 400, 700, "host-1", "key-1", CancellationToken.None);

        Assert.Equal(GoCardlessSamples.RefundId, refund.Id);
        Assert.Equal("paid", refund.Status);
        Assert.Equal("host-1", refund.HostRefundId);
        Assert.Equal(1, handler.Count(HttpMethod.Get, GoCardlessSamples.RefundPath));
    }

    /// <summary>A refund idempotency conflict that names no resource is raised: there is nothing to fetch.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateRefundAsync_ConflictNamingNoResource_Raises()
    {
        var handler = new FakeHttpMessageHandler();
        var conflict = GoCardlessSamples.Error("invalid_state", GoCardlessErrorCodes.IdempotentCreationConflict);
        handler.Reply(HttpMethod.Post, GoCardlessSamples.RefundsPath, HttpStatusCode.Conflict, conflict);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => CreateClient(handler).CreateRefundAsync(
                GoCardlessSamples.PaymentId, 400, 700, "host-1", "key-1", CancellationToken.None));

        Assert.Equal(HttpStatusCode.Conflict, ex.HttpStatus);
        Assert.Single(handler.Requests);
    }

    /// <summary>
    /// The HTTP client the plugin sends on does not follow a redirect, which is the rule a host of 3.7.0 or later keeps
    /// for the client it gives a payment plugin; the SDK contract check proves it against a local listener.
    /// </summary>
    /// <returns>A task that completes when the check has run.</returns>
    [Fact]
    public async Task HttpClient_RedirectAnswer_IsNotFollowed()
    {
        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(
            () => new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }));
    }

    /// <summary>A client cannot be built without a token.</summary>
    [Fact]
    public void Constructor_BlankToken_Refuses()
    {
        using var http = new HttpClient(new FakeHttpMessageHandler());

        Assert.Throws<ArgumentException>(
            () => new GoCardlessApiClient(
                http,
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
