using System.Net;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Application;

/// <summary>
/// The webhook for a payment that failed or was charged back, also after it was confirmed: it traces the payment to its
/// billing request at GoCardless and only asks the host to read that order, never reversing anything itself.
/// </summary>
public sealed class GoCardlessWebhookReversalTests
{
    /// <summary>A harness whose sandbox webhook secret is the test secret.</summary>
    /// <returns>The harness.</returns>
    private static GatewayHarness Harness()
    {
        return new GatewayHarness(new Dictionary<string, string?>
        {
            [GoCardlessConfigKeys.SandboxWebhookSecret] = WebhookCalls.Secret,
        });
    }

    /// <summary>The payment answer, linking the sample mandate.</summary>
    /// <param name="status">The payment status word.</param>
    /// <returns>The JSON.</returns>
    private static string PaymentWithMandate(string status)
    {
        return "{\"payments\":{\"id\":\"" + GoCardlessSamples.PaymentId + "\",\"status\":\"" + status
            + "\",\"amount\":1050,\"currency\":\"EUR\",\"links\":{\"mandate\":\"" + GoCardlessSamples.MandateId + "\"}}}";
    }

    /// <summary>A billing request list page.</summary>
    /// <param name="after">The JSON of the next cursor, <c>null</c> on the last page.</param>
    /// <param name="paymentId">The payment the one billing request on the page names.</param>
    /// <param name="id">The billing request id.</param>
    /// <returns>The JSON.</returns>
    private static string BillingRequestList(string after, string paymentId, string id)
    {
        return "{\"billing_requests\":[{\"id\":\"" + id + "\",\"status\":\"fulfilled\",\"links\":{\"payment_request_payment\":\""
            + paymentId + "\"}}],\"meta\":{\"cursors\":{\"before\":null,\"after\":" + after + "}}}";
    }

    /// <summary>Answers the look-up of the sample payment with the given billing request list.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="list">The billing request list answer.</param>
    private static void GivenTheLookup(GatewayHarness harness, string list)
    {
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentPath, HttpStatusCode.OK, PaymentWithMandate("charged_back"));
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.MandatePath, HttpStatusCode.OK, GoCardlessSamples.Mandate());
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestsPath, HttpStatusCode.OK, list);
    }

    /// <summary>A signed failed or charged back payment event asks the host to read the billing request it came from.</summary>
    /// <param name="action">The event action.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("failed")]
    [InlineData("charged_back")]
    public async Task HandleAsync_PaymentTakenBack_AsksTheHostToReadItsBillingRequest(string action)
    {
        using var harness = Harness();
        GivenTheLookup(
            harness, BillingRequestList("null", GoCardlessSamples.PaymentId, GoCardlessSamples.BillingRequestId));
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.PaymentEvent(action, GoCardlessSamples.PaymentId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), host), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Equal(new[] { GoCardlessSamples.BillingRequestId }, host.Requested.ToArray());
        Assert.All(harness.Handler.Requests, r => Assert.Equal(HttpMethod.Get, r.Method));
    }

    /// <summary>A payment no billing request of its customer names (a stored charge) asks the host for nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_PaymentFromNoBillingRequest_AsksNothing()
    {
        using var harness = Harness();
        GivenTheLookup(harness, BillingRequestList("null", "PM0000OTHER", "BRQ0000OTHER"));
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.PaymentEvent("charged_back", GoCardlessSamples.PaymentId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), host), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A look-up GoCardless cannot answer now is answered 503, so GoCardless delivers again and the reversal is not lost.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_LookupFails_Answers503()
    {
        using var harness = Harness();
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.PaymentPath,
            HttpStatusCode.InternalServerError,
            GoCardlessSamples.Error("gocardless"));
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.PaymentEvent("failed", GoCardlessSamples.PaymentId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), host), CancellationToken.None);

        Assert.Equal(503, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A forged payment event is refused before anything is looked up.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_UnsignedPaymentEvent_IsRefusedWithoutALookup()
    {
        using var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.PaymentEvent("charged_back", GoCardlessSamples.PaymentId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, "another-secret"), host), CancellationToken.None);

        Assert.Equal(498, reply.Status);
        Assert.Empty(host.Requested);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>Other payment events (for example <c>confirmed</c>) are acknowledged and cause no look-up.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_OtherPaymentEvent_IsAcknowledgedWithoutALookup()
    {
        using var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.PaymentEvent("confirmed", GoCardlessSamples.PaymentId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), host), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Empty(host.Requested);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A host without the payment capability is not worth a look-up: the event is acknowledged and nothing is called.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_HostWithoutCapability_SkipsTheLookup()
    {
        using var harness = Harness();
        var body = WebhookCalls.PaymentEvent("charged_back", GoCardlessSamples.PaymentId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), new PlainHostApi()), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Empty(harness.Handler.Requests);
    }
}
