using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.GoCardless.Application;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Application;

/// <summary>How the settings of the plugin choose the environment, the token, the currency and what is required, and that the two environments never mix.</summary>
public sealed class GoCardlessConfigurationTests
{
    /// <summary>Sets up an answer for the sample billing request that any token can read.</summary>
    /// <param name="harness">The harness.</param>
    private static void GivenAPendingBillingRequest(GatewayHarness harness)
    {
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, GoCardlessSamples.BillingRequest("pending", null));
    }

    /// <summary>The mode decides which token authorises the calls and which API host receives them; an empty mode means the sandbox.</summary>
    /// <param name="mode">The mode setting.</param>
    /// <param name="expectedToken">The token the call must carry.</param>
    /// <param name="expectedHost">The API host the call must go to.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("sandbox", GatewayHarness.SandboxToken, "api-sandbox.gocardless.com")]
    [InlineData("live", GatewayHarness.LiveToken, "api.gocardless.com")]
    [InlineData("LIVE", GatewayHarness.LiveToken, "api.gocardless.com")]
    [InlineData(null, GatewayHarness.SandboxToken, "api-sandbox.gocardless.com")]
    [InlineData("", GatewayHarness.SandboxToken, "api-sandbox.gocardless.com")]
    public async Task Mode_ChoosesTheTokenAndTheHost(string? mode, string expectedToken, string expectedHost)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [GoCardlessConfigKeys.Mode] = mode });
        GivenAPendingBillingRequest(harness);

        await harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.All(harness.Handler.Requests, r =>
        {
            Assert.Equal("Bearer " + expectedToken, r.Headers["Authorization"]);
            Assert.Equal(expectedHost, r.Host);
        });
    }

    /// <summary>A mode that is neither sandbox nor live is refused instead of guessed, so live money is never reached by a typo.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Mode_RefusesAnUnknownValue()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [GoCardlessConfigKeys.Mode] = "production" });

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The token of the active mode is required before anything is sent.</summary>
    /// <param name="mode">The active mode.</param>
    /// <param name="missingToken">The setting to remove.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("sandbox", GoCardlessConfigKeys.SandboxAccessToken)]
    [InlineData("live", GoCardlessConfigKeys.LiveAccessToken)]
    public async Task AccessToken_IsRequiredForTheActiveMode(string mode, string missingToken)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [GoCardlessConfigKeys.Mode] = mode, [missingToken] = null });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None));

        Assert.Contains(missingToken, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The token of the inactive mode may be absent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task AccessToken_OfTheOtherModeMayBeAbsent()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [GoCardlessConfigKeys.LiveAccessToken] = null });
        GivenAPendingBillingRequest(harness);

        await harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A live token saved for sandbox mode (or the reverse) is refused before any call, and the message does not repeat the token.</summary>
    /// <param name="mode">The active mode.</param>
    /// <param name="setting">The setting that holds the wrong token.</param>
    /// <param name="wrongToken">The token of the other kind.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("sandbox", GoCardlessConfigKeys.SandboxAccessToken, GatewayHarness.LiveToken)]
    [InlineData("live", GoCardlessConfigKeys.LiveAccessToken, GatewayHarness.SandboxToken)]
    public async Task AccessToken_MustBelongToTheMode(string mode, string setting, string wrongToken)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [GoCardlessConfigKeys.Mode] = mode, [setting] = wrongToken });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None));

        Assert.Contains(setting, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(wrongToken, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The sandbox host never receives the live token and the live host never receives the sandbox token, even when the other mode is looked up.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Tokens_NeverReachTheOtherEnvironmentsHost()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.NotFound, GoCardlessSamples.Error("invalid_api_usage", "resource_not_found"));

        await harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.Equal(2, harness.Handler.Requests.Count);
        Assert.Contains(harness.Handler.Requests, r => r.Host == "api-sandbox.gocardless.com" && r.Headers["Authorization"] == "Bearer " + GatewayHarness.SandboxToken);
        Assert.Contains(harness.Handler.Requests, r => r.Host == "api.gocardless.com" && r.Headers["Authorization"] == "Bearer " + GatewayHarness.LiveToken);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Host == "api.gocardless.com" && r.Headers["Authorization"] == "Bearer " + GatewayHarness.SandboxToken);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Host == "api-sandbox.gocardless.com" && r.Headers["Authorization"] == "Bearer " + GatewayHarness.LiveToken);
    }

    /// <summary>A token pasted with spaces or a line break around it is trimmed before it is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task AccessToken_IsTrimmed()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [GoCardlessConfigKeys.SandboxAccessToken] = "  " + GatewayHarness.SandboxToken + "\n" });
        GivenAPendingBillingRequest(harness);

        await harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.Equal("Bearer " + GatewayHarness.SandboxToken, Assert.Single(harness.Handler.Requests).Headers["Authorization"]);
    }

    /// <summary>The currency setting decides the numeric code the host compares invoices against.</summary>
    /// <param name="alpha">The currency setting.</param>
    /// <param name="numeric">The expected numeric code.</param>
    [Theory]
    [InlineData("GBP", "826")]
    [InlineData("eur", "978")]
    [InlineData(null, "978")]
    public void CurrencyCode_FollowsTheSetting(string? alpha, string numeric)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [GoCardlessConfigKeys.Currency] = alpha });

        Assert.Equal(numeric, harness.Gateway.CurrencyCode);
    }

    /// <summary>The plugin charges only in its own currency; an invoice in another one is not offered GoCardless.</summary>
    [Fact]
    public void AcceptsCurrency_IsTrueOnlyForTheConfiguredCurrency()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [GoCardlessConfigKeys.Currency] = "GBP" });
        IPaymentPlugin plugin = harness.Gateway;

        Assert.True(plugin.AcceptsCurrency("826"));
        Assert.False(plugin.AcceptsCurrency("978"));
    }

    /// <summary>A currency the plugin does not take payments in is refused when the plugin is used.</summary>
    [Fact]
    public void CurrencyCode_RefusesAnUnsupportedCurrency()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [GoCardlessConfigKeys.Currency] = "USD" });

        Assert.Throws<InvalidOperationException>(() => harness.Gateway.CurrencyCode);
    }

    /// <summary>The plugin id matches the manifest id, which is also the middle segment of every setting key.</summary>
    [Fact]
    public void PluginId_IsGoCardless()
    {
        Assert.Equal("gocardless", GoCardlessPaymentGateway.PluginId);
    }
}
