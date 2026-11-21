using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Application;

/// <summary>The webhook: who it accepts, what it asks the host to read and what it never does.</summary>
public sealed class GoCardlessWebhookTests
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

    /// <summary>Reads the text an answer carries.</summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The body text.</returns>
    private static string TextOf(PluginReply reply)
    {
        return Encoding.UTF8.GetString(reply.RawBody.Span);
    }

    /// <summary>A signed delivery that fulfils, cancels or fails a billing request asks the host to read it.</summary>
    /// <param name="action">The event action.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("fulfilled")]
    [InlineData("cancelled")]
    [InlineData("failed")]
    public async Task HandleAsync_SignedBillingRequestEnd_AsksTheHostToReadTheOrder(string action)
    {
        using var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.BillingRequestEvent(action, GoCardlessSamples.BillingRequestId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), host), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Equal(new[] { GoCardlessSamples.BillingRequestId }, host.Requested.ToArray());
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The same order named twice in one delivery is read once.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_SameOrderTwice_AsksOnce()
    {
        using var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var one = WebhookCalls.BillingRequestEvent("fulfilled", GoCardlessSamples.BillingRequestId);
        var body = one.Replace("]}", "," + one[(one.IndexOf('[') + 1)..]);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), host), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Single(host.Requested);
    }

    /// <summary>A signature made with another secret is refused with 498 and nothing is read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_WrongSignature_IsRefusedWith498()
    {
        using var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.BillingRequestEvent("fulfilled", GoCardlessSamples.BillingRequestId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, "another-secret"), host), CancellationToken.None);

        Assert.Equal(498, reply.Status);
        Assert.Empty(host.Requested);
        Assert.DoesNotContain(
            harness.Logger.Entries, entry => entry.Message.Contains(WebhookCalls.Secret, StringComparison.Ordinal));
    }

    /// <summary>A delivery with no signature header is refused with 498.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_NoSignature_IsRefusedWith498()
    {
        using var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.BillingRequestEvent("fulfilled", GoCardlessSamples.BillingRequestId);

        var reply = await harness.Gateway.HandleAsync(WebhookCalls.Call(body, null, host), CancellationToken.None);

        Assert.Equal(498, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A body changed after it was signed is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_BodyChangedAfterSigning_IsRefusedWith498()
    {
        using var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.BillingRequestEvent("fulfilled", GoCardlessSamples.BillingRequestId);
        var signature = WebhookCalls.Sign(body, WebhookCalls.Secret);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body.Replace("fulfilled", "failed"), signature, host), CancellationToken.None);

        Assert.Equal(498, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>While no webhook secret is saved nothing is accepted, and the answer lets GoCardless retry.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_NoSecretSaved_Answers503()
    {
        using var harness = new GatewayHarness();
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.BillingRequestEvent("fulfilled", GoCardlessSamples.BillingRequestId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, string.Empty), host), CancellationToken.None);

        Assert.Equal(503, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A signed body that is not a delivery is answered 400.</summary>
    /// <param name="body">The body text.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("[]")]
    public async Task HandleAsync_SignedBodyThatIsNotADelivery_Answers400(string body)
    {
        using var harness = Harness();
        var host = new RecordingPaymentHostApi();

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), host), CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>Events that are not the end of a billing request are acknowledged and not acted on.</summary>
    /// <param name="body">The signed body text.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("{\"events\":[{\"resource_type\":\"payments\",\"action\":\"failed\",\"links\":{\"payment\":\"PM1\"}}]}")]
    [InlineData("{\"events\":[{\"resource_type\":\"mandates\",\"action\":\"cancelled\",\"links\":{\"mandate\":\"MD1\"}}]}")]
    [InlineData("{\"events\":[{\"resource_type\":\"refunds\",\"action\":\"paid\",\"links\":{\"refund\":\"RF1\"}}]}")]
    [InlineData("{\"events\":[{\"resource_type\":\"billing_requests\",\"action\":\"flow_visited\",\"links\":{\"billing_request\":\"BRQ1\"}}]}")]
    [InlineData("{\"events\":[{\"resource_type\":\"billing_requests\",\"action\":\"fulfilled\",\"links\":{}}]}")]
    [InlineData("{\"events\":[null]}")]
    [InlineData("{\"events\":[]}")]
    public async Task HandleAsync_OtherEvents_AreAcknowledgedAndIgnored(string body)
    {
        using var harness = Harness();
        var host = new RecordingPaymentHostApi();

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), host), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A host without the payment capability still gets the delivery accepted, with a warning logged.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_PlainHostApi_AcceptsTheDeliveryAndWarns()
    {
        using var harness = Harness();
        var body = WebhookCalls.BillingRequestEvent("fulfilled", GoCardlessSamples.BillingRequestId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), new PlainHostApi()),
            CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Contains(harness.Logger.Entries, entry => entry.Message.Contains("cannot be asked", StringComparison.Ordinal));
    }

    /// <summary>The live secret is the one checked in live mode, and the sandbox secret is then not accepted.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_LiveMode_ChecksTheLiveSecret()
    {
        using var harness = new GatewayHarness(new Dictionary<string, string?>
        {
            [GoCardlessConfigKeys.Mode] = "live",
            [GoCardlessConfigKeys.SandboxWebhookSecret] = "sandbox-secret",
            [GoCardlessConfigKeys.LiveWebhookSecret] = WebhookCalls.Secret,
        });
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.BillingRequestEvent("cancelled", GoCardlessSamples.BillingRequestId);

        var accepted = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, WebhookCalls.Secret), host), CancellationToken.None);
        var refused = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, "sandbox-secret"), host), CancellationToken.None);

        Assert.Equal(200, accepted.Status);
        Assert.Equal(498, refused.Status);
        Assert.Single(host.Requested);
        Assert.Equal("Accepted.", TextOf(accepted));
    }
}
