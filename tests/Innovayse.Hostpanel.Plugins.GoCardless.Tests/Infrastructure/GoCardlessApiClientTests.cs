using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Infrastructure;

/// <summary>The low-level client: authentication, the hosts, the bodies it sends, parsing of answers and what failures reveal.</summary>
public sealed class GoCardlessApiClientTests
{
    /// <summary>The currency every create call of these tests uses.</summary>
    private static readonly GoCardlessCurrency Euro = new("EUR", "978");

    /// <summary>A payment instruction the host would send.</summary>
    private static readonly PaymentInstruction Instruction = new("INV-1", 1050, "https://shop.example.test/back", "Invoice 1", "nl");

    /// <summary>Builds a client against a fake GoCardless.</summary>
    /// <param name="handler">The fake GoCardless.</param>
    /// <param name="mode">The environment of the client.</param>
    /// <returns>The client.</returns>
    private static GoCardlessApiClient CreateClient(FakeHttpMessageHandler handler, GoCardlessMode mode = GoCardlessMode.Sandbox)
    {
        return new GoCardlessApiClient(new HttpClient(handler), mode, GatewayHarness.SandboxToken, NullLogger.Instance);
    }

    /// <summary>Every call carries the token as a bearer token, the API version and asks for JSON, and goes to the host of the environment.</summary>
    /// <param name="live">Whether the client is for the live environment; otherwise it is for the sandbox.</param>
    /// <param name="host">The host the call must reach.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(false, "api-sandbox.gocardless.com")]
    [InlineData(true, "api.gocardless.com")]
    public async Task GetBillingRequestAsync_AuthenticatesAndNamesTheApiVersion(bool live, string host)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, GoCardlessSamples.BillingRequest("pending", null));

        await CreateClient(handler, live ? GoCardlessMode.Live : GoCardlessMode.Sandbox).GetBillingRequestAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(host, request.Host);
        Assert.Equal("Bearer " + GatewayHarness.SandboxToken, request.Headers["Authorization"]);
        Assert.Equal("2015-07-06", request.Headers["GoCardless-Version"]);
        Assert.Contains("application/json", request.Headers["Accept"], StringComparison.Ordinal);
        Assert.False(request.Headers.ContainsKey("Idempotency-Key"));
    }

    /// <summary>A billing request answer is read into the plugin's own billing request, with the payment it created.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetBillingRequestAsync_ReadsTheBillingRequest()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, GoCardlessSamples.BillingRequest("fulfilled"));

        var billingRequest = await CreateClient(handler).GetBillingRequestAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.Equal(GoCardlessSamples.BillingRequestId, billingRequest.Id);
        Assert.Equal("fulfilled", billingRequest.Status);
        Assert.Equal(GoCardlessSamples.PaymentId, billingRequest.PaymentId);
    }

    /// <summary>A payment answer is read into the plugin's own payment, with the amounts as numbers of minor units.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_ReadsThePayment()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentPath, HttpStatusCode.OK, GoCardlessSamples.Payment("confirmed", "1050", "EUR", "300"));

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
    public async Task GetPaymentAsync_RaisesOnAnAmountThatIsNotAWholeNumber()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentPath, HttpStatusCode.OK, GoCardlessSamples.Payment("confirmed", "10.5"));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => CreateClient(handler).GetPaymentAsync(GoCardlessSamples.PaymentId, CancellationToken.None));

        Assert.Null(ex.HttpStatus);
    }

    /// <summary>An id is escaped, so it can never change the path or the query of the call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_EscapesThePaymentId()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, "/payments/PM_a%2Fb", HttpStatusCode.OK, GoCardlessSamples.Payment("confirmed"));

        await CreateClient(handler).GetPaymentAsync("PM_a/b", CancellationToken.None);

        Assert.Equal("/payments/PM_a%2Fb", Assert.Single(handler.Requests).Path);
    }

    /// <summary>The create call wraps the payment request under the plural name, sends the idempotency key, and sends no language or webhook.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateBillingRequestAsync_SendsThePaymentRequestAndTheIdempotencyKey()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, GoCardlessSamples.BillingRequestsPath, HttpStatusCode.Created, GoCardlessSamples.BillingRequest("pending", null));

        var billingRequest = await CreateClient(handler).CreateBillingRequestAsync(Instruction, Euro, false, "key-1", CancellationToken.None);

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
    public async Task CreateBillingRequestAsync_FetchesTheBillingRequestOfAnIdempotencyConflict()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.BillingRequestsPath,
            HttpStatusCode.Conflict,
            GoCardlessSamples.Error("invalid_state", GoCardlessApiException.IdempotentCreationConflict, GoCardlessSamples.BillingRequestId));
        handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, GoCardlessSamples.BillingRequest("pending", null));

        var billingRequest = await CreateClient(handler).CreateBillingRequestAsync(Instruction, Euro, true, "key-1", CancellationToken.None);

        Assert.Equal(GoCardlessSamples.BillingRequestId, billingRequest.Id);
        Assert.Equal(1, handler.Count(HttpMethod.Get, GoCardlessSamples.BillingRequestPath));
    }

    /// <summary>An idempotency conflict that names no resource is raised, since there is nothing to fetch.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateBillingRequestAsync_RaisesAnIdempotencyConflictThatNamesNoResource()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.BillingRequestsPath,
            HttpStatusCode.Conflict,
            GoCardlessSamples.Error("invalid_state", GoCardlessApiException.IdempotentCreationConflict));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => CreateClient(handler).CreateBillingRequestAsync(Instruction, Euro, true, "key-1", CancellationToken.None));

        Assert.Null(ex.IdempotentConflictResourceId);
    }

    /// <summary>The flow call names the billing request, sends the payer back to the return address and carries no idempotency key, since the API does not take one there.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateFlowAsync_SendsTheBillingRequestAndReadsTheHostedPage()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, GoCardlessSamples.FlowsPath, HttpStatusCode.Created, GoCardlessSamples.Flow());

        var hostedPage = await CreateClient(handler).CreateFlowAsync(GoCardlessSamples.BillingRequestId, "https://shop.example.test/back", CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.False(request.Headers.ContainsKey("Idempotency-Key"));
        Assert.Equal(GoCardlessSamples.SandboxHostedPage, hostedPage);
        var body = JsonDocument.Parse(request.Body).RootElement.GetProperty("billing_request_flows");
        Assert.Equal("https://shop.example.test/back", body.GetProperty("redirect_uri").GetString());
        Assert.Equal(GoCardlessSamples.BillingRequestId, body.GetProperty("links").GetProperty("billing_request").GetString());
    }

    /// <summary>The refund list is read with the host ids of its metadata; a refund without the member has no host refund id.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListRefundsAsync_ReadsTheRefundsAndTheirHostIds()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.RefundsPath,
            HttpStatusCode.OK,
            GoCardlessSamples.RefundList(GoCardlessSamples.RefundObject("paid", "host-1"), GoCardlessSamples.RefundObject("paid", null, "RF0000OTHER")));

        var page = await CreateClient(handler).ListRefundsAsync(GoCardlessSamples.PaymentId, CancellationToken.None);

        Assert.Equal(2, page.Refunds.Count);
        Assert.Equal("host-1", page.Refunds[0].HostRefundId);
        Assert.Null(page.Refunds[1].HostRefundId);
        Assert.False(page.HasMore);
    }

    /// <summary>An answer without refunds is an empty list.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListRefundsAsync_ReturnsEmptyWhenThereAreNone()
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
    public async Task ListRefundsAsync_ReportsThatMoreRefundsExist()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, GoCardlessSamples.RefundsPath, HttpStatusCode.OK, GoCardlessSamples.RefundListWithNextPage(GoCardlessSamples.RefundObject("paid")));

        var page = await CreateClient(handler).ListRefundsAsync(GoCardlessSamples.PaymentId, CancellationToken.None);

        Assert.True(page.HasMore);
    }

    /// <summary>A refusal is raised with the status and the error codes, and neither the token nor the free-text message appears in it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetBillingRequestAsync_ReportsARefusalWithoutTheTokenOrTheMessage()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.Unauthorized, GoCardlessSamples.Error("invalid_api_usage", "access_token_not_found"));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => CreateClient(handler).GetBillingRequestAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.HttpStatus);
        Assert.Equal("invalid_api_usage", ex.ErrorType);
        Assert.Equal("access_token_not_found", ex.Reason);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(GoCardlessSamples.Message, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>An error page that is not JSON still raises the failure with the status alone.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetBillingRequestAsync_RaisesOnAnErrorPageThatIsNotJson()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.BadGateway, "<html>bad gateway</html>");

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => CreateClient(handler).GetBillingRequestAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None));

        Assert.Equal(HttpStatusCode.BadGateway, ex.HttpStatus);
        Assert.Null(ex.ErrorType);
        Assert.Null(ex.Reason);
    }

    /// <summary>A success answer that is not the promised JSON is a failure, not an empty billing request.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetBillingRequestAsync_RaisesOnABodyThatIsNotJson()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, "not json");

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => CreateClient(handler).GetBillingRequestAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None));

        Assert.Null(ex.HttpStatus);
    }

    /// <summary>A client cannot be built without a token.</summary>
    [Fact]
    public void Constructor_RefusesABlankToken()
    {
        Assert.Throws<ArgumentException>(() => new GoCardlessApiClient(new HttpClient(new FakeHttpMessageHandler()), GoCardlessMode.Sandbox, " ", NullLogger.Instance));
    }

    /// <summary>A mode that is not defined has no host, so a client for it cannot send anything.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetBillingRequestAsync_RefusesAModeThatIsNotDefined()
    {
        var handler = new FakeHttpMessageHandler();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => CreateClient(handler, (GoCardlessMode)0).GetBillingRequestAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None));

        Assert.Empty(handler.Requests);
    }
}
