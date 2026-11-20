using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.GoCardless.Application;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Application;

/// <summary>
/// The status report behind Test Connection: one cheap authenticated read, worded with fixed sentences that never carry
/// a token or the words of GoCardless.
/// </summary>
public sealed class GoCardlessConnectionStatusTests
{
    /// <summary>Asks the gateway of a harness for its status report.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The report.</returns>
    private static Task<PluginStatusReport> ReportAsync(GatewayHarness harness)
    {
        return harness.Gateway.GetStatusAsync(CancellationToken.None);
    }

    /// <summary>A token GoCardless accepts is healthy, and the read is one creditor with the token of the mode.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_AcceptedToken_IsHealthy()
    {
        using var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.CreditorsPath, HttpStatusCode.OK, "{\"creditors\":[]}");

        var report = await ReportAsync(harness);

        Assert.Equal(PluginHealth.Healthy, report.Health);
        Assert.Equal(GoCardlessConnectionReports.ConnectedDetail, report.Detail);
        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal("?limit=1", request.Query);
        Assert.Equal("Bearer " + GatewayHarness.SandboxToken, request.Headers["Authorization"]);
    }

    /// <summary>A refused token is unavailable with the fixed sentence, and neither the token nor GoCardless's words appear.</summary>
    /// <param name="status">The HTTP status of the refusal.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task GetStatusAsync_RefusedToken_IsUnavailableWithoutLeakingAnything(HttpStatusCode status)
    {
        using var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, GoCardlessSamples.CreditorsPath, status, GoCardlessSamples.Error("invalid_api_usage"));

        var report = await ReportAsync(harness);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Equal(GoCardlessConnectionReports.RefusedDetail, report.Detail);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(GoCardlessSamples.Message, report.Detail, StringComparison.Ordinal);
    }

    /// <summary>A rate limited read is degraded, because the token may well work a moment later.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_RateLimited_IsDegraded()
    {
        using var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.CreditorsPath,
            HttpStatusCode.TooManyRequests,
            GoCardlessSamples.Error("rate_limit_exceeded"));

        var report = await ReportAsync(harness);

        Assert.Equal(PluginHealth.Degraded, report.Health);
        Assert.Equal(GoCardlessConnectionReports.RateLimitedDetail, report.Detail);
    }

    /// <summary>A failure on the GoCardless side is unavailable.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ServerError_IsUnavailable()
    {
        using var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, GoCardlessSamples.CreditorsPath, HttpStatusCode.InternalServerError, "oops");

        var report = await ReportAsync(harness);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Equal(GoCardlessConnectionReports.UnavailableDetail, report.Detail);
    }

    /// <summary>Settings that are not complete are reported without a call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_MissingToken_IsReportedWithoutACall()
    {
        using var harness = new GatewayHarness(
            new Dictionary<string, string?> { [GoCardlessConfigKeys.SandboxAccessToken] = null });

        var report = await ReportAsync(harness);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Equal(GoCardlessConnectionReports.NotConfiguredDetail, report.Detail);
        Assert.Empty(harness.Handler.Requests);
    }
}
