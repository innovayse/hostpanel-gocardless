using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Application;

/// <summary>Starting a payment: what is sent to GoCardless, what the payer is redirected to, and what is refused.</summary>
public sealed class GoCardlessCreatePaymentTests
{
    /// <summary>A payment instruction the host would send.</summary>
    private static readonly PaymentInstruction Instruction = new("INV-1", 1050, "https://shop.example.test/back", "Invoice 1", "en");

    /// <summary>Sets up the two calls a payment makes on a harness.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="hostedPage">The hosted page address the flow answers.</param>
    private static void GivenAHostedPage(GatewayHarness harness, string? hostedPage = GoCardlessSamples.SandboxHostedPage)
    {
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.BillingRequestsPath, HttpStatusCode.Created, GoCardlessSamples.BillingRequest("pending", null));
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.FlowsPath, HttpStatusCode.Created, GoCardlessSamples.Flow(hostedPage));
    }

    /// <summary>The payer is redirected to the hosted page GoCardless names, and the billing request id is the gateway order id.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ReturnsTheHostedPageSession()
    {
        var harness = new GatewayHarness();
        GivenAHostedPage(harness);

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal(GoCardlessSamples.BillingRequestId, session.GatewayOrderId);
        Assert.Equal(GoCardlessSamples.SandboxHostedPage, session.RedirectUrl);
    }

    /// <summary>The billing request carries the amount as a whole number of minor units, the configured currency, the fallback choice and the order number.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SendsThePaymentRequest()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [GoCardlessConfigKeys.Currency] = "GBP" });
        GivenAHostedPage(harness);

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        var sent = JsonDocument.Parse(harness.Handler.Requests.First(r => r.Path == GoCardlessSamples.BillingRequestsPath).Body).RootElement.GetProperty("billing_requests");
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
    public async Task CreatePaymentAsync_UsesTheOrderNumberWhenThereIsNoDescription()
    {
        var harness = new GatewayHarness();
        GivenAHostedPage(harness);

        await harness.Gateway.CreatePaymentAsync(Instruction with { Description = null }, CancellationToken.None);

        var body = harness.Handler.Requests.First(r => r.Path == GoCardlessSamples.BillingRequestsPath).Body;
        Assert.Contains("\"description\":\"INV-1\"", body, StringComparison.Ordinal);
    }

    /// <summary>The flow sends the payer back to the host's address, both when it ends and when there is no way forward, and names the billing request.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SendsThePayerBackToTheReturnUrl()
    {
        var harness = new GatewayHarness();
        GivenAHostedPage(harness);

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        var flow = JsonDocument.Parse(harness.Handler.Requests.First(r => r.Path == GoCardlessSamples.FlowsPath).Body).RootElement.GetProperty("billing_request_flows");
        Assert.Equal(Instruction.ReturnUrl, flow.GetProperty("redirect_uri").GetString());
        Assert.Equal(Instruction.ReturnUrl, flow.GetProperty("exit_uri").GetString());
        Assert.Equal(GoCardlessSamples.BillingRequestId, flow.GetProperty("links").GetProperty("billing_request").GetString());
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
    public async Task CreatePaymentAsync_FollowsTheFallbackSetting(string? setting, bool expected)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [GoCardlessConfigKeys.BankDebitFallback] = setting });
        GivenAHostedPage(harness);

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        var body = harness.Handler.Requests.First(r => r.Path == GoCardlessSamples.BillingRequestsPath).Body;
        Assert.Equal(expected, JsonDocument.Parse(body).RootElement.GetProperty("billing_requests").GetProperty("fallback_enabled").GetBoolean());
        Assert.DoesNotContain("webhook", body, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A fallback setting that is neither true nor false is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RefusesAFallbackSettingThatIsNotABoolean()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [GoCardlessConfigKeys.BankDebitFallback] = "maybe" });

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A retry of the same request repeats the idempotency key, and a changed amount or fallback choice does not.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RepeatsTheKeyOnlyForTheSameRequest()
    {
        var harness = new GatewayHarness();
        GivenAHostedPage(harness);

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);
        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);
        await harness.Gateway.CreatePaymentAsync(Instruction with { AmountMinor = 2000 }, CancellationToken.None);

        var keys = harness.Handler.Requests.Where(r => r.Path == GoCardlessSamples.BillingRequestsPath).Select(r => r.Headers["Idempotency-Key"]).ToArray();
        Assert.Equal(keys[0], keys[1]);
        Assert.NotEqual(keys[0], keys[2]);
    }

    /// <summary>A retry that meets its own earlier billing request (the idempotency conflict) continues with that billing request.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ContinuesWithTheEarlierBillingRequestOnAnIdempotencyConflict()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.BillingRequestsPath,
            HttpStatusCode.Conflict,
            GoCardlessSamples.Error("invalid_state", GoCardlessApiException.IdempotentCreationConflict, GoCardlessSamples.BillingRequestId));
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, GoCardlessSamples.BillingRequest("pending", null));
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.FlowsPath, HttpStatusCode.Created, GoCardlessSamples.Flow());

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal(GoCardlessSamples.BillingRequestId, session.GatewayOrderId);
    }

    /// <summary>A conflict that is not an idempotency conflict is raised, not followed.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RaisesAConflictThatIsNotAnIdempotencyConflict()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.BillingRequestsPath,
            HttpStatusCode.Conflict,
            GoCardlessSamples.Error("invalid_state", "resource_in_use", GoCardlessSamples.BillingRequestId));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(HttpStatusCode.Conflict, ex.HttpStatus);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, GoCardlessSamples.BillingRequestPath));
    }

    /// <summary>A return address that is not https is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RefusesAReturnUrlThatIsNotHttps()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction with { ReturnUrl = "http://shop.example.test/back" }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>An amount that is not above zero, or does not fit the 32-bit integer GoCardless takes, is refused before any call and never wrapped around.</summary>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(0L)]
    [InlineData(-5L)]
    [InlineData(int.MaxValue + 1L)]
    [InlineData(long.MaxValue)]
    public async Task CreatePaymentAsync_RefusesAnAmountOutsideWhatGoCardlessTakes(long amountMinor)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => harness.Gateway.CreatePaymentAsync(Instruction with { AmountMinor = amountMinor }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The largest amount GoCardless takes is sent as it is.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SendsTheLargestAmountGoCardlessTakes()
    {
        var harness = new GatewayHarness();
        GivenAHostedPage(harness);

        await harness.Gateway.CreatePaymentAsync(Instruction with { AmountMinor = int.MaxValue }, CancellationToken.None);

        var body = harness.Handler.Requests.First(r => r.Path == GoCardlessSamples.BillingRequestsPath).Body;
        Assert.Contains("\"amount\":2147483647", body, StringComparison.Ordinal);
    }

    /// <summary>An address that is not the hosted page of the mode is never handed to the host as a redirect: another host, the other environment's host, or plain http.</summary>
    /// <param name="mode">The configured mode.</param>
    /// <param name="hostedPage">The address the flow answers.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("sandbox", "https://evil.example.test/pay")]
    [InlineData("sandbox", GoCardlessSamples.LiveHostedPage)]
    [InlineData("sandbox", "http://pay-sandbox.gocardless.com/billing/static/flow?id=BRF1")]
    [InlineData("sandbox", "https://pay-sandbox.gocardless.com.evil.example.test/flow")]
    [InlineData("live", GoCardlessSamples.SandboxHostedPage)]
    public async Task CreatePaymentAsync_RefusesAHostedPageThatIsNotOfTheMode(string mode, string hostedPage)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [GoCardlessConfigKeys.Mode] = mode });
        GivenAHostedPage(harness, hostedPage);

        await Assert.ThrowsAsync<GoCardlessApiException>(() => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));
    }

    /// <summary>In live mode the live hosted page is accepted.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_AcceptsTheLiveHostedPageInLiveMode()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [GoCardlessConfigKeys.Mode] = "live" });
        GivenAHostedPage(harness, GoCardlessSamples.LiveHostedPage);

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal(GoCardlessSamples.LiveHostedPage, session.RedirectUrl);
    }

    /// <summary>An answer without a hosted page address is a failure, not an empty redirect.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RefusesAnAnswerWithoutAHostedPage()
    {
        var harness = new GatewayHarness();
        GivenAHostedPage(harness, null);

        await Assert.ThrowsAsync<GoCardlessApiException>(() => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));
    }

    /// <summary>An answer without a billing request id is a failure and no flow is created.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RefusesAnAnswerWithoutABillingRequestId()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.BillingRequestsPath, HttpStatusCode.Created, GoCardlessSamples.BillingRequest("pending", null, string.Empty));

        await Assert.ThrowsAsync<GoCardlessApiException>(() => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.FlowsPath));
    }

    /// <summary>A refusal by GoCardless is raised and reveals neither the token nor GoCardless's free text.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RaisesARefusalWithoutLeaking()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.BillingRequestsPath,
            HttpStatusCode.UnprocessableEntity,
            GoCardlessSamples.Error("validation_failed", "invalid_amount"));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, ex.HttpStatus);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(GoCardlessSamples.Message, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(harness.Logger.Entries, entry => entry.Message.Contains(GatewayHarness.SandboxToken, StringComparison.Ordinal)
            || entry.Message.Contains(GoCardlessSamples.Message, StringComparison.Ordinal));
    }
}
