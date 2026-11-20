using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Application;

/// <summary>
/// Cancelling a payment that has not settled: a billing request nobody finished is cancelled whole, a fulfilled one only
/// through its payment while GoCardless still lets it, and money that is on its way or collected is never touched.
/// </summary>
public sealed class GoCardlessCancelPaymentTests
{
    /// <summary>Sets up the read of the sample billing request.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="status">The billing request status word.</param>
    /// <param name="paymentId">The payment it names, or <see langword="null"/> for none.</param>
    private static void GivenABillingRequest(
        GatewayHarness harness, string status, string? paymentId = GoCardlessSamples.PaymentId)
    {
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            HttpStatusCode.OK,
            GoCardlessSamples.BillingRequest(status, paymentId));
    }

    /// <summary>Sets up the read of the sample payment.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="status">The payment status word.</param>
    private static void GivenAPayment(GatewayHarness harness, string status)
    {
        harness.Handler.Reply(
            HttpMethod.Get, GoCardlessSamples.PaymentPath, HttpStatusCode.OK, GoCardlessSamples.Payment(status));
    }

    /// <summary>Asks the gateway of a harness to cancel the sample billing request.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The result of the cancellation.</returns>
    private static Task<PaymentCancelResult> CancelAsync(GatewayHarness harness)
    {
        return harness.Gateway.CancelPaymentAsync(GoCardlessSamples.BillingRequestId, CancellationToken.None);
    }

    /// <summary>A billing request nobody has completed is cancelled as a whole.</summary>
    /// <param name="status">The billing request status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("pending")]
    [InlineData("ready_to_fulfil")]
    public async Task CancelPaymentAsync_OpenBillingRequest_IsCancelled(string status)
    {
        using var harness = new GatewayHarness();
        GivenABillingRequest(harness, status, null);
        harness.Handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.BillingRequestCancelPath,
            HttpStatusCode.OK,
            GoCardlessSamples.BillingRequest("cancelled", null));

        var result = await CancelAsync(harness);

        Assert.Equal(PaymentCancelOutcome.Cancelled, result.Outcome);
        Assert.Equal(GoCardlessSamples.BillingRequestId, result.GatewayReference);
        var post = harness.Handler.Requests.Single(r => r.Method == HttpMethod.Post);
        Assert.Equal("{\"data\":{}}", post.Body);
    }

    /// <summary>A billing request that is cancelled already answers so, and nothing is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_CancelledBillingRequest_IsAlreadyCancelled()
    {
        using var harness = new GatewayHarness();
        GivenABillingRequest(harness, "cancelled", null);

        var result = await CancelAsync(harness);

        Assert.Equal(PaymentCancelOutcome.AlreadyCancelled, result.Outcome);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>A billing request that GoCardless is fulfilling is not cancelled, and nothing is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_FulfillingBillingRequest_IsNotCancellable()
    {
        using var harness = new GatewayHarness();
        GivenABillingRequest(harness, "fulfilling", null);

        var result = await CancelAsync(harness);

        Assert.Equal(PaymentCancelOutcome.NotCancellable, result.Outcome);
        Assert.Null(result.GatewayReference);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>A cancel GoCardless refuses as the wrong state is an answer, not a fault.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_BillingRequestGoCardlessWillNotCancel_IsNotCancellable()
    {
        using var harness = new GatewayHarness();
        GivenABillingRequest(harness, "pending", null);
        harness.Handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.BillingRequestCancelPath,
            HttpStatusCode.UnprocessableEntity,
            GoCardlessSamples.Error("invalid_state"));

        var result = await CancelAsync(harness);

        Assert.Equal(PaymentCancelOutcome.NotCancellable, result.Outcome);
    }

    /// <summary>A fulfilled billing request whose payment is not yet submitted is cancelled through the payment.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_PaymentPendingSubmission_CancelsThePayment()
    {
        using var harness = new GatewayHarness();
        GivenABillingRequest(harness, "fulfilled");
        GivenAPayment(harness, "pending_submission");
        harness.Handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.PaymentCancelPath,
            HttpStatusCode.OK,
            GoCardlessSamples.Payment("cancelled"));

        var result = await CancelAsync(harness);

        Assert.Equal(PaymentCancelOutcome.Cancelled, result.Outcome);
        Assert.Equal(GoCardlessSamples.PaymentId, result.GatewayReference);
    }

    /// <summary>A payment that is cancelled already answers so.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_PaymentCancelled_IsAlreadyCancelled()
    {
        using var harness = new GatewayHarness();
        GivenABillingRequest(harness, "fulfilled");
        GivenAPayment(harness, "cancelled");

        var result = await CancelAsync(harness);

        Assert.Equal(PaymentCancelOutcome.AlreadyCancelled, result.Outcome);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>A payment that is submitted, collected or finished is never cancelled; a refund is the way back.</summary>
    /// <param name="status">The payment status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("pending_customer_approval")]
    [InlineData("submitted")]
    [InlineData("confirmed")]
    [InlineData("paid_out")]
    [InlineData("failed")]
    [InlineData("charged_back")]
    public async Task CancelPaymentAsync_PaymentOnItsWayOrDone_IsNotCancellable(string status)
    {
        using var harness = new GatewayHarness();
        GivenABillingRequest(harness, "fulfilled");
        GivenAPayment(harness, status);

        var result = await CancelAsync(harness);

        Assert.Equal(PaymentCancelOutcome.NotCancellable, result.Outcome);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>A payment GoCardless will no longer cancel is an answer, and a fulfilled request without payment has none.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_PaymentGoCardlessWillNotCancelOrNoPayment_IsNotCancellable()
    {
        using var refused = new GatewayHarness();
        GivenABillingRequest(refused, "fulfilled");
        GivenAPayment(refused, "pending_submission");
        refused.Handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.PaymentCancelPath,
            HttpStatusCode.UnprocessableEntity,
            GoCardlessSamples.Error("invalid_state", "cancellation_failed"));
        using var none = new GatewayHarness();
        GivenABillingRequest(none, "fulfilled", null);

        Assert.Equal(PaymentCancelOutcome.NotCancellable, (await CancelAsync(refused)).Outcome);
        Assert.Equal(PaymentCancelOutcome.NotCancellable, (await CancelAsync(none)).Outcome);
    }

    /// <summary>An unknown status or an answer for another billing request is an unknown outcome, so it is raised.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelPaymentAsync_UnknownStatusOrOtherBillingRequest_Throws()
    {
        using var unknown = new GatewayHarness();
        GivenABillingRequest(unknown, "something_new");
        using var other = new GatewayHarness();
        other.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            HttpStatusCode.OK,
            GoCardlessSamples.BillingRequest("pending", null, "BRQ0000OTHER"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => CancelAsync(unknown));
        await Assert.ThrowsAsync<InvalidOperationException>(() => CancelAsync(other));

        Assert.DoesNotContain(unknown.Handler.Requests, r => r.Method == HttpMethod.Post);
        Assert.DoesNotContain(other.Handler.Requests, r => r.Method == HttpMethod.Post);
    }
}
