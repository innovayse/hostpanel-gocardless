using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Application;

/// <summary>Reading a payment's state: how each GoCardless status maps to the host's states, and what is reported when paid.</summary>
public sealed class GoCardlessGetStatusTests
{
    /// <summary>Sets up a fulfilled billing request that names the sample payment, and the payment itself.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="payment">The payment answer.</param>
    private static void GivenAPayment(GatewayHarness harness, string payment)
    {
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, GoCardlessSamples.BillingRequest("fulfilled"));
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentPath, HttpStatusCode.OK, payment);
    }

    /// <summary>A confirmed or paid out payment is paid, with the payment id as transaction, the amount in minor units and the numeric currency.</summary>
    /// <param name="raw">The GoCardless payment status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("confirmed")]
    [InlineData("paid_out")]
    public async Task GetStatusAsync_ReportsASettledPaymentAsPaid(string raw)
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness, GoCardlessSamples.Payment(raw));

        var status = await harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(GoCardlessSamples.PaymentId, status.TransactionId);
        Assert.Equal(1050, status.AmountMinor);
        Assert.Equal("978", status.Currency);
        Assert.Equal(raw, status.RawStatus);
    }

    /// <summary>A pound payment is reported with its own numeric currency.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ReportsTheCurrencyOfThePayment()
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness, GoCardlessSamples.Payment("confirmed", "2500", "GBP"));

        var status = await harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.Equal(2500, status.AmountMinor);
        Assert.Equal("826", status.Currency);
    }

    /// <summary>A bank debit that GoCardless has not confirmed yet is pending and carries no transaction, however far it has got.</summary>
    /// <param name="raw">The GoCardless payment status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("pending_customer_approval")]
    [InlineData("pending_submission")]
    [InlineData("submitted")]
    [InlineData("something_new")]
    public async Task GetStatusAsync_ReportsAnUnsettledPaymentAsPending(string raw)
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness, GoCardlessSamples.Payment(raw));

        var status = await harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
        Assert.Equal(raw, status.RawStatus);
    }

    /// <summary>A cancelled, denied, failed or charged back payment is declined.</summary>
    /// <param name="raw">The GoCardless payment status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("cancelled")]
    [InlineData("customer_approval_denied")]
    [InlineData("failed")]
    [InlineData("charged_back")]
    public async Task GetStatusAsync_ReportsAFinishedUnpaidPaymentAsDeclined(string raw)
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness, GoCardlessSamples.Payment(raw));

        var status = await harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Null(status.TransactionId);
    }

    /// <summary>A billing request the payer has not finished is pending and the payment is not read.</summary>
    /// <param name="raw">The GoCardless billing request status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("pending")]
    [InlineData("ready_to_fulfil")]
    [InlineData("fulfilling")]
    [InlineData("something_new")]
    public async Task GetStatusAsync_ReportsAnUnfinishedBillingRequestAsPending(string raw)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, GoCardlessSamples.BillingRequest(raw, null));

        var status = await harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A cancelled billing request is declined.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ReportsACancelledBillingRequestAsDeclined()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, GoCardlessSamples.BillingRequest("cancelled", null));

        var status = await harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
    }

    /// <summary>A fulfilled billing request that names no payment is pending with a warning, never paid.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ReportsAFulfilledBillingRequestWithoutAPaymentAsPendingWithAWarning()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, GoCardlessSamples.BillingRequest("fulfilled", null));

        var status = await harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Contains(harness.Logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("names no payment", StringComparison.Ordinal));
    }

    /// <summary>An answer for another billing request is pending with a warning, whatever status it carries.</summary>
    /// <param name="raw">The billing request status of the answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("fulfilled")]
    [InlineData("cancelled")]
    public async Task GetStatusAsync_ReportsAnAnswerForAnotherBillingRequestAsPendingWithAWarning(string raw)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, GoCardlessSamples.BillingRequest(raw, id: "BRQ0000OTHER"));

        var status = await harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Contains(harness.Logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("another one", StringComparison.Ordinal));
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>An answer for another payment is pending with a warning, even when it says confirmed or failed.</summary>
    /// <param name="raw">The payment status of the answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("confirmed")]
    [InlineData("failed")]
    public async Task GetStatusAsync_ReportsAnAnswerForAnotherPaymentAsPendingWithAWarning(string raw)
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness, GoCardlessSamples.Payment(raw, id: "PM0000OTHER"));

        var status = await harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
        Assert.Contains(harness.Logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("another payment", StringComparison.Ordinal));
    }

    /// <summary>A settled payment whose amount is missing, zero, negative or too large, or whose currency is missing or unknown, is pending with a warning, never paid.</summary>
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
    public async Task GetStatusAsync_ReportsASettledAnswerThatDoesNotCheckOutAsPendingWithAWarning(string? amount, string? currency)
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness, GoCardlessSamples.Payment("confirmed", amount, currency));

        var status = await harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
        Assert.Null(status.Currency);
        Assert.Contains(harness.Logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("does not check out", StringComparison.Ordinal));
    }

    /// <summary>A billing request GoCardless does not know is declined.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ReportsAnUnknownBillingRequestAsDeclined()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.NotFound, GoCardlessSamples.Error("invalid_api_usage", "resource_not_found"));

        var status = await harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
    }

    /// <summary>A payment the billing request names but GoCardless does not know is raised, never declined: only the billing request being unknown declines.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_RaisesAMissingPaymentOfAKnownBillingRequest()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, GoCardlessSamples.BillingRequest("fulfilled"));
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentPath, HttpStatusCode.NotFound, GoCardlessSamples.Error("invalid_api_usage", "resource_not_found"));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None));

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
    public async Task GetStatusAsync_RaisesARefusalInsteadOfDeclining(HttpStatusCode status)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, status, GoCardlessSamples.Error("invalid_api_usage", "refused"));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None));

        Assert.Equal(status, ex.HttpStatus);
    }

    /// <summary>An unreadable answer is raised, not read as a state.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_RaisesAnAnswerThatIsNotTheExpectedJson()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, "{\"unexpected\":{}}");

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None));

        Assert.Null(ex.HttpStatus);
    }

    /// <summary>A blank order id is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_RefusesABlankId()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.GetStatusAsync(" ", CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A billing request unknown under the token of the mode but known under the token of the other mode is a mode mismatch, raised with a clear message that holds no token.</summary>
    /// <param name="mode">The configured mode.</param>
    /// <param name="modeToken">The token of the configured mode.</param>
    /// <param name="otherToken">The token of the other mode.</param>
    /// <param name="otherMode">The name of the other mode.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("sandbox", GatewayHarness.SandboxToken, GatewayHarness.LiveToken, "live")]
    [InlineData("live", GatewayHarness.LiveToken, GatewayHarness.SandboxToken, "sandbox")]
    public async Task GetStatusAsync_RaisesAModeMismatchWhenTheBillingRequestIsInTheOtherMode(string mode, string modeToken, string otherToken, string otherMode)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [GoCardlessConfigKeys.Mode] = mode });
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.NotFound, GoCardlessSamples.Error("invalid_api_usage", "resource_not_found"), modeToken);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, GoCardlessSamples.BillingRequest("fulfilled"), otherToken);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None));

        Assert.Contains(otherMode + " mode", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(modeToken, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(otherToken, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>When the look under the other mode's token is itself refused (bad token, rate limit, outage), that is raised: the question was not answered, so the payment is not declined.</summary>
    /// <param name="status">The HTTP status of the answer under the other token.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task GetStatusAsync_RaisesWhenTheOtherModeLookupIsRefused(HttpStatusCode status)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.NotFound, GoCardlessSamples.Error("invalid_api_usage", "resource_not_found"), GatewayHarness.SandboxToken);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, status, GoCardlessSamples.Error("invalid_api_usage", "refused"), GatewayHarness.LiveToken);

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None));

        Assert.Equal(status, ex.HttpStatus);
    }

    /// <summary>A billing request unknown under both tokens, or with no token saved for the other mode, stays declined.</summary>
    /// <param name="otherTokenIsSaved">Whether the live token is saved.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetStatusAsync_DeclinesABillingRequestUnknownInEveryMode(bool otherTokenIsSaved)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [GoCardlessConfigKeys.LiveAccessToken] = otherTokenIsSaved ? GatewayHarness.LiveToken : null });
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.NotFound, GoCardlessSamples.Error("invalid_api_usage", "resource_not_found"));

        var status = await harness.Gateway.GetStatusAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Equal(otherTokenIsSaved ? 2 : 1, harness.Handler.Requests.Count);
    }
}
