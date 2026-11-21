using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions.Enums;
using Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Application;

/// <summary>
/// Starting a payment: what is sent to GoCardless, what the payer is redirected to, and what is refused.
/// </summary>
public sealed class GoCardlessCreatePaymentTests
{
    /// <summary>A payment instruction the host would send.</summary>
    private static readonly PaymentInstruction Instruction =
        new("INV-1", 1050, "https://shop.example.test/back", "Invoice 1", "en");

    /// <summary>Sets up the two calls a payment makes on a harness.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="hostedPage">The hosted page address the flow answers.</param>
    private static void GivenAHostedPage(
        GatewayHarness harness, string? hostedPage = GoCardlessSamples.SandboxHostedPage)
    {
        var billingRequest = GoCardlessSamples.BillingRequest("pending", null);
        harness.Handler.Reply(
            HttpMethod.Post, GoCardlessSamples.BillingRequestsPath, HttpStatusCode.Created, billingRequest);
        harness.Handler.Reply(
            HttpMethod.Post, GoCardlessSamples.FlowsPath, HttpStatusCode.Created, GoCardlessSamples.Flow(hostedPage));
    }

    /// <summary>Reads the body of the create-billing-request call a harness received.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The body text.</returns>
    private static string BillingRequestBody(GatewayHarness harness)
    {
        return harness.Handler.Requests.First(r => r.Path == GoCardlessSamples.BillingRequestsPath).Body;
    }

    /// <summary>
    /// The payer is redirected to the hosted page GoCardless names, and the billing request id is the order id.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ValidInstruction_ReturnsTheHostedPageSession()
    {
        using var harness = new GatewayHarness();
        GivenAHostedPage(harness);

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal(GoCardlessSamples.BillingRequestId, session.GatewayOrderId);
        Assert.Equal(GoCardlessSamples.SandboxHostedPage, session.RedirectUrl);
    }

    /// <summary>
    /// The billing request carries the amount as a whole number of minor units, the currency, the fallback and the
    /// order number of the host's invoice.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ValidInstruction_SendsThePaymentRequest()
    {
        using var harness = new GatewayHarness(
            new Dictionary<string, string?> { [GoCardlessConfigKeys.Currency] = "GBP" });
        GivenAHostedPage(harness);

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        var sent = JsonDocument.Parse(BillingRequestBody(harness)).RootElement.GetProperty("billing_requests");
        var payment = sent.GetProperty("payment_request");
        Assert.Equal(1050, payment.GetProperty("amount").GetInt32());
        Assert.Equal("GBP", payment.GetProperty("currency").GetString());
        Assert.Equal("Invoice 1", payment.GetProperty("description").GetString());
        Assert.True(sent.GetProperty("fallback_enabled").GetBoolean());
        Assert.Equal("INV-1", sent.GetProperty("metadata").GetProperty("orderNumber").GetString());
    }

    /// <summary>Without a description the order number stands in.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NoDescription_UsesTheOrderNumber()
    {
        using var harness = new GatewayHarness();
        GivenAHostedPage(harness);

        await harness.Gateway.CreatePaymentAsync(Instruction with { Description = null }, CancellationToken.None);

        Assert.Contains("\"description\":\"INV-1\"", BillingRequestBody(harness), StringComparison.Ordinal);
    }

    /// <summary>A description longer than the documented limit is cut to it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_LongDescription_CutsItToTheDocumentedLength()
    {
        using var harness = new GatewayHarness();
        GivenAHostedPage(harness);
        var longText = new string('x', GoCardlessDescriptions.MaxLength + 50);

        await harness.Gateway.CreatePaymentAsync(Instruction with { Description = longText }, CancellationToken.None);

        var sent = JsonDocument.Parse(BillingRequestBody(harness)).RootElement;
        var billingRequest = sent.GetProperty("billing_requests");
        var paymentRequest = billingRequest.GetProperty("payment_request");
        var description = paymentRequest.GetProperty("description");
        Assert.Equal(GoCardlessDescriptions.MaxLength, description.GetString()?.Length);
    }

    /// <summary>
    /// The flow sends the payer back to the host's address, when it ends and when there is no way forward.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ValidInstruction_SendsThePayerBackToTheReturnUrl()
    {
        using var harness = new GatewayHarness();
        GivenAHostedPage(harness);

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        var body = harness.Handler.Requests.First(r => r.Path == GoCardlessSamples.FlowsPath).Body;
        var flow = JsonDocument.Parse(body).RootElement.GetProperty("billing_request_flows");
        Assert.Equal(Instruction.ReturnUrl, flow.GetProperty("redirect_uri").GetString());
        Assert.Equal(Instruction.ReturnUrl, flow.GetProperty("exit_uri").GetString());
        var linked = flow.GetProperty("links").GetProperty("billing_request").GetString();
        Assert.Equal(GoCardlessSamples.BillingRequestId, linked);
    }

    /// <summary>The fallback setting decides whether a bank debit is offered, and no webhook address is sent.</summary>
    /// <param name="setting">The setting value.</param>
    /// <param name="expected">Whether the billing request allows the fallback.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    [InlineData("False", false)]
    [InlineData(null, true)]
    [InlineData("", true)]
    public async Task CreatePaymentAsync_FallbackSetting_FollowsTheSetting(string? setting, bool expected)
    {
        using var harness = new GatewayHarness(
            new Dictionary<string, string?> { [GoCardlessConfigKeys.BankDebitFallback] = setting });
        GivenAHostedPage(harness);

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        var body = BillingRequestBody(harness);
        var sent = JsonDocument.Parse(body).RootElement.GetProperty("billing_requests");
        Assert.Equal(expected, sent.GetProperty("fallback_enabled").GetBoolean());
        Assert.DoesNotContain("webhook", body, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A fallback setting that is neither true nor false is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_FallbackNotABoolean_RefusesBeforeAnyCall()
    {
        using var harness = new GatewayHarness(
            new Dictionary<string, string?> { [GoCardlessConfigKeys.BankDebitFallback] = "maybe" });

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A retry of the same request repeats the idempotency key, and a changed amount does not.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RetryAndChangedAmount_KeepTheKeyOnlyForTheRetry()
    {
        using var harness = new GatewayHarness();
        GivenAHostedPage(harness);

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);
        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);
        await harness.Gateway.CreatePaymentAsync(Instruction with { AmountMinor = 2000 }, CancellationToken.None);

        var keys = harness.Handler.Requests
            .Where(r => r.Path == GoCardlessSamples.BillingRequestsPath)
            .Select(r => r.Headers["Idempotency-Key"])
            .ToArray();
        Assert.Equal(keys[0], keys[1]);
        Assert.NotEqual(keys[0], keys[2]);
    }

    /// <summary>
    /// A retry that meets its own earlier billing request (the idempotency conflict) continues with it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_IdempotencyConflict_ContinuesWithTheEarlierBillingRequest()
    {
        using var harness = new GatewayHarness();
        var conflict = GoCardlessSamples.Error(
            "invalid_state", GoCardlessErrorCodes.IdempotentCreationConflict, GoCardlessSamples.BillingRequestId);
        harness.Handler.Reply(
            HttpMethod.Post, GoCardlessSamples.BillingRequestsPath, HttpStatusCode.Conflict, conflict);
        var earlier = GoCardlessSamples.BillingRequest("pending", null);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, earlier);
        harness.Handler.Reply(
            HttpMethod.Post, GoCardlessSamples.FlowsPath, HttpStatusCode.Created, GoCardlessSamples.Flow());

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal(GoCardlessSamples.BillingRequestId, session.GatewayOrderId);
    }

    /// <summary>A conflict that is not an idempotency conflict is raised, not followed.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_OtherConflict_IsRaisedNotFollowed()
    {
        using var harness = new GatewayHarness();
        var conflict = GoCardlessSamples.Error("invalid_state", "resource_in_use", GoCardlessSamples.BillingRequestId);
        harness.Handler.Reply(
            HttpMethod.Post, GoCardlessSamples.BillingRequestsPath, HttpStatusCode.Conflict, conflict);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(HttpStatusCode.Conflict, ex.HttpStatus);
        Assert.Equal(GoCardlessFailureKind.VendorError, ex.Kind);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, GoCardlessSamples.BillingRequestPath));
    }

    /// <summary>A return address that is not https is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_HttpReturnUrl_RefusesBeforeAnyCall()
    {
        using var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(
                Instruction with { ReturnUrl = "http://shop.example.test/back" }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// An amount that is not above zero, or does not fit the 32-bit integer GoCardless takes, is refused before any
    /// call, so nothing is sent.
    /// </summary>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(0L)]
    [InlineData(-5L)]
    [InlineData(int.MaxValue + 1L)]
    [InlineData(long.MaxValue)]
    public async Task CreatePaymentAsync_AmountOutsideTheRange_RefusesBeforeAnyCall(long amountMinor)
    {
        using var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.CreatePaymentAsync(
                Instruction with { AmountMinor = amountMinor }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The largest amount GoCardless takes is sent as it is.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_LargestAmount_IsSentAsItIs()
    {
        using var harness = new GatewayHarness();
        GivenAHostedPage(harness);

        await harness.Gateway.CreatePaymentAsync(
            Instruction with { AmountMinor = int.MaxValue }, CancellationToken.None);

        Assert.Contains("\"amount\":2147483647", BillingRequestBody(harness), StringComparison.Ordinal);
    }

    /// <summary>
    /// An address that is not the hosted page of the mode is never handed to the host as a redirect: another host, the
    /// other environment's host, plain http, another port or user information.
    /// </summary>
    /// <param name="mode">The configured mode.</param>
    /// <param name="hostedPage">The address the flow answers.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("sandbox", "https://evil.example.test/pay")]
    [InlineData("sandbox", GoCardlessSamples.LiveHostedPage)]
    [InlineData("sandbox", "http://pay-sandbox.gocardless.com/billing/static/flow?id=BRF1")]
    [InlineData("sandbox", "https://pay-sandbox.gocardless.com.evil.example.test/flow")]
    [InlineData("sandbox", "https://pay-sandbox.gocardless.com:8443/billing/static/flow?id=BRF1")]
    [InlineData("sandbox", "https://user@pay-sandbox.gocardless.com/billing/static/flow?id=BRF1")]
    [InlineData("live", GoCardlessSamples.SandboxHostedPage)]
    public async Task CreatePaymentAsync_HostedPageNotOfTheMode_RaisesForeignHostedPage(string mode, string hostedPage)
    {
        using var harness = new GatewayHarness(
            new Dictionary<string, string?> { [GoCardlessConfigKeys.Mode] = mode });
        GivenAHostedPage(harness, hostedPage);

        var ex = await Assert.ThrowsAsync<GoCardlessRejectedException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(GoCardlessRejection.ForeignHostedPage, ex.Rejection);
    }

    /// <summary>
    /// A payment whose billing request call times out, or cannot reach GoCardless, is raised with its own kind, and no
    /// flow is created. Neither the token nor the detail of the connection fault is revealed.
    /// </summary>
    /// <param name="kind">The name of the kind of failure.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(nameof(GoCardlessFailureKind.Timeout))]
    [InlineData(nameof(GoCardlessFailureKind.Transport))]
    public async Task CreatePaymentAsync_BillingRequestTimesOutOrFails_Raises(string kind)
    {
        var expected = Enum.Parse<GoCardlessFailureKind>(kind);
        using var harness = new GatewayHarness();
        harness.Handler.Interrupt(
            HttpMethod.Post, GoCardlessSamples.BillingRequestsPath, FakeInterruptions.Of(expected));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(expected, ex.Kind);
        Assert.Single(harness.Handler.Requests);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(FakeInterruptions.ConnectionDetail, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A payment whose billing request exists but whose flow call times out, or cannot reach GoCardless, is raised with
    /// its own kind, and the payer gets no redirect.
    /// </summary>
    /// <param name="kind">The name of the kind of failure.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(nameof(GoCardlessFailureKind.Timeout))]
    [InlineData(nameof(GoCardlessFailureKind.Transport))]
    public async Task CreatePaymentAsync_FlowTimesOutOrFails_Raises(string kind)
    {
        var expected = Enum.Parse<GoCardlessFailureKind>(kind);
        using var harness = new GatewayHarness();
        var billingRequest = GoCardlessSamples.BillingRequest("pending", null);
        harness.Handler.Reply(
            HttpMethod.Post, GoCardlessSamples.BillingRequestsPath, HttpStatusCode.Created, billingRequest);
        harness.Handler.Interrupt(HttpMethod.Post, GoCardlessSamples.FlowsPath, FakeInterruptions.Of(expected));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(expected, ex.Kind);
        Assert.Equal(2, harness.Handler.Requests.Count);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A billing request call that GoCardless answers with 429 or a 5xx status is raised with its own kind, and no flow
    /// is created, so the host can tell a call to retry later from a refusal.
    /// </summary>
    /// <param name="status">The HTTP status of the answer.</param>
    /// <param name="kind">The name of the kind the status must raise.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, nameof(GoCardlessFailureKind.RateLimited))]
    [InlineData(HttpStatusCode.InternalServerError, nameof(GoCardlessFailureKind.ServerError))]
    [InlineData(HttpStatusCode.ServiceUnavailable, nameof(GoCardlessFailureKind.ServerError))]
    public async Task CreatePaymentAsync_BillingRequestRateLimitedOrServerFault_RaisesItsKind(
        HttpStatusCode status, string kind)
    {
        using var harness = new GatewayHarness();
        var refusal = GoCardlessSamples.Error("gocardless", "refused");
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.BillingRequestsPath, status, refusal);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(Enum.Parse<GoCardlessFailureKind>(kind), ex.Kind);
        Assert.Equal(status, ex.HttpStatus);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// A flow call that GoCardless answers with 429 or a 5xx status is raised with its own kind, and the payer gets no
    /// redirect.
    /// </summary>
    /// <param name="status">The HTTP status of the answer.</param>
    /// <param name="kind">The name of the kind the status must raise.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, nameof(GoCardlessFailureKind.RateLimited))]
    [InlineData(HttpStatusCode.BadGateway, nameof(GoCardlessFailureKind.ServerError))]
    public async Task CreatePaymentAsync_FlowRateLimitedOrServerFault_RaisesItsKind(HttpStatusCode status, string kind)
    {
        using var harness = new GatewayHarness();
        var billingRequest = GoCardlessSamples.BillingRequest("pending", null);
        harness.Handler.Reply(
            HttpMethod.Post, GoCardlessSamples.BillingRequestsPath, HttpStatusCode.Created, billingRequest);
        var refusal = GoCardlessSamples.Error("gocardless", "refused");
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.FlowsPath, status, refusal);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(Enum.Parse<GoCardlessFailureKind>(kind), ex.Kind);
        Assert.Equal(2, harness.Handler.Requests.Count);
    }

    /// <summary>
    /// A billing request whose answer body breaks while it is read, after the headers arrived, is raised as a
    /// transport failure without an inner exception, and no flow is created.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_BillingRequestBodyReadBreaks_RaisesTransport()
    {
        using var harness = new GatewayHarness();
        harness.Handler.ReplyWith(
            HttpMethod.Post,
            GoCardlessSamples.BillingRequestsPath,
            new FakeReply(HttpStatusCode.Created, string.Empty, BodyReadFails: true));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(GoCardlessFailureKind.Transport, ex.Kind);
        Assert.Null(ex.InnerException);
        Assert.Single(harness.Handler.Requests);
        Assert.DoesNotContain(FakeInterruptions.ConnectionDetail, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>In live mode the live hosted page is accepted.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_LiveMode_AcceptsTheLiveHostedPage()
    {
        using var harness = new GatewayHarness(
            new Dictionary<string, string?> { [GoCardlessConfigKeys.Mode] = "live" });
        GivenAHostedPage(harness, GoCardlessSamples.LiveHostedPage);

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal(GoCardlessSamples.LiveHostedPage, session.RedirectUrl);
    }

    /// <summary>An answer without a hosted page address is an unreadable answer, not an empty redirect.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NoHostedPage_RaisesUnreadableBody()
    {
        using var harness = new GatewayHarness();
        GivenAHostedPage(harness, null);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(GoCardlessFailureKind.UnreadableBody, ex.Kind);
    }

    /// <summary>An answer without a billing request id is unreadable and no flow is created.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NoBillingRequestId_RaisesUnreadableBodyAndCreatesNoFlow()
    {
        using var harness = new GatewayHarness();
        var noId = GoCardlessSamples.BillingRequest("pending", null, string.Empty);
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.BillingRequestsPath, HttpStatusCode.Created, noId);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(GoCardlessFailureKind.UnreadableBody, ex.Kind);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.FlowsPath));
    }

    /// <summary>Reads the body of the create-flow call a harness received.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The body as a JSON element.</returns>
    private static JsonElement FlowBody(GatewayHarness harness)
    {
        var body = harness.Handler.Requests.First(r => r.Path == GoCardlessSamples.FlowsPath).Body;
        return JsonDocument.Parse(body).RootElement.GetProperty("billing_request_flows");
    }

    /// <summary>The payer's e-mail address and a language GoCardless lists prefill the hosted page.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_EmailAndListedLanguage_PrefillTheFlow()
    {
        using var harness = new GatewayHarness();
        GivenAHostedPage(harness);

        await harness.Gateway.CreatePaymentAsync(
            Instruction with { PayerEmail = "payer@example.test", Language = "fr" }, CancellationToken.None);

        var flow = FlowBody(harness);
        Assert.Equal("fr", flow.GetProperty("language").GetString());
        Assert.Equal(
            "payer@example.test", flow.GetProperty("prefilled_customer").GetProperty("email").GetString());
        Assert.DoesNotContain(
            harness.Logger.Entries, entry => entry.Message.Contains("payer@example.test", StringComparison.Ordinal));
    }

    /// <summary>The payer's name, phone number and country prefill the hosted page, without being logged.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NamePhoneAndCountry_PrefillTheCustomer()
    {
        using var harness = new GatewayHarness();
        GivenAHostedPage(harness);

        await harness.Gateway.CreatePaymentAsync(
            Instruction with
            {
                PayerEmail = null,
                PayerName = "Ada Lovelace",
                PayerPhone = "+44 1234 567890",
                BillingCountry = "gb",
            },
            CancellationToken.None);

        var customer = FlowBody(harness).GetProperty("prefilled_customer");
        Assert.Equal("Ada", customer.GetProperty("given_name").GetString());
        Assert.Equal("Lovelace", customer.GetProperty("family_name").GetString());
        Assert.Equal("GB", customer.GetProperty("country_code").GetString());
        Assert.Equal("+441234567890", customer.GetProperty("phone_number").GetString());
        Assert.False(customer.TryGetProperty("email", out _));
        Assert.DoesNotContain(
            harness.Logger.Entries, entry => entry.Message.Contains("Lovelace", StringComparison.Ordinal));
    }

    /// <summary>An unknown e-mail address and a language GoCardless does not list send no prefill at all.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NoEmailAndUnlistedLanguage_SendsNoPrefill()
    {
        using var harness = new GatewayHarness();
        GivenAHostedPage(harness);

        await harness.Gateway.CreatePaymentAsync(
            Instruction with { PayerEmail = null, Language = "ru" }, CancellationToken.None);

        var flow = FlowBody(harness);
        Assert.False(flow.TryGetProperty("language", out _));
        Assert.False(flow.TryGetProperty("prefilled_customer", out _));
    }

    /// <summary>
    /// A payment that saves the method asks for a mandate in the same billing request, for the customer the host named,
    /// and is a request of its own for the idempotency key.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SavePaymentMethod_AsksForAMandateForTheCustomer()
    {
        using var harness = new GatewayHarness();
        GivenAHostedPage(harness);
        using var plain = new GatewayHarness();
        GivenAHostedPage(plain);

        await harness.Gateway.CreatePaymentAsync(
            Instruction with { SavePaymentMethod = true, CustomerRef = GoCardlessSamples.CustomerId },
            CancellationToken.None);
        await plain.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        var sent = JsonDocument.Parse(BillingRequestBody(harness)).RootElement.GetProperty("billing_requests");
        Assert.Equal("EUR", sent.GetProperty("mandate_request").GetProperty("currency").GetString());
        Assert.Equal(
            GoCardlessSamples.CustomerId, sent.GetProperty("links").GetProperty("customer").GetString());
        Assert.Equal(1050, sent.GetProperty("payment_request").GetProperty("amount").GetInt32());
        var saving = harness.Handler.Requests.First(r => r.Path == GoCardlessSamples.BillingRequestsPath);
        var other = plain.Handler.Requests.First(r => r.Path == GoCardlessSamples.BillingRequestsPath);
        Assert.NotEqual(saving.Headers["Idempotency-Key"], other.Headers["Idempotency-Key"]);
        Assert.DoesNotContain("mandate_request", BillingRequestBody(plain), StringComparison.Ordinal);
    }

    /// <summary>A payment that saves the method without naming the customer is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SavePaymentMethodWithoutCustomer_IsRefusedBeforeAnyCall()
    {
        using var harness = new GatewayHarness();
        GivenAHostedPage(harness);

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(
                Instruction with { SavePaymentMethod = true, CustomerRef = null }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A refusal by GoCardless is raised and reveals neither the token nor GoCardless's free text.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_VendorRefusal_RaisesWithoutLeaking()
    {
        using var harness = new GatewayHarness();
        var refusal = GoCardlessSamples.Error("validation_failed", "invalid_amount");
        harness.Handler.Reply(
            HttpMethod.Post, GoCardlessSamples.BillingRequestsPath, HttpStatusCode.UnprocessableEntity, refusal);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, ex.HttpStatus);
        Assert.Equal(GoCardlessFailureKind.VendorError, ex.Kind);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(GoCardlessSamples.Message, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(
            harness.Logger.Entries,
            entry => entry.Message.Contains(GatewayHarness.SandboxToken, StringComparison.Ordinal)
                || entry.Message.Contains(GoCardlessSamples.Message, StringComparison.Ordinal));
    }
}
