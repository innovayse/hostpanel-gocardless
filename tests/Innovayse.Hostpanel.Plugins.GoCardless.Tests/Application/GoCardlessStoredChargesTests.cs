using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions.Enums;
using Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Application;

/// <summary>
/// Charging a stored method, a Direct Debit mandate: what is sent, how a payment that is still being submitted, one that
/// was collected and one that was refused are told apart, and how a charge is found again by the host's key.
/// </summary>
public sealed class GoCardlessStoredChargesTests
{
    /// <summary>A charge the host would make against the sample mandate, in euros.</summary>
    private static readonly StoredChargeInstruction Instruction = new(
        GoCardlessSamples.CustomerId,
        GoCardlessSamples.MandateId,
        1050,
        "978",
        "INV-1",
        GoCardlessSamples.ChargeKey,
        null);

    /// <summary>Sets up the read of the sample mandate.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="status">The mandate status word.</param>
    /// <param name="customerId">The customer the mandate names.</param>
    private static void GivenAMandate(
        GatewayHarness harness, string status = "active", string customerId = GoCardlessSamples.CustomerId)
    {
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.MandatePath,
            HttpStatusCode.OK,
            GoCardlessSamples.Mandate(status, customerId));
    }

    /// <summary>Sets up the answer that creates a payment against the mandate.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="status">The payment status word.</param>
    private static void GivenThePaymentIsCreated(GatewayHarness harness, string status)
    {
        harness.Handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.PaymentsPath,
            HttpStatusCode.Created,
            GoCardlessSamples.MandatePayment(status));
    }

    /// <summary>
    /// The payment is taken against the mandate with the amount, the currency, the invoice reference as description, the
    /// host's key in the metadata and a key of the host's key as the idempotency key; while it is submitted it is pending.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChargeAsync_ChargeableMandate_SendsThePaymentAndReportsItPending()
    {
        using var harness = new GatewayHarness();
        GivenAMandate(harness);
        GivenThePaymentIsCreated(harness, "pending_submission");

        var result = await harness.Gateway.ChargeAsync(Instruction, CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Pending, result.Outcome);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        var request = harness.Handler.Requests.Single(r => r.Method == HttpMethod.Post);
        Assert.Equal(GoCardlessRequestIds.ForCharge(GoCardlessSamples.ChargeKey), request.Headers["Idempotency-Key"]);
        var payment = JsonDocument.Parse(request.Body).RootElement.GetProperty("payments");
        Assert.Equal(1050, payment.GetProperty("amount").GetInt32());
        Assert.Equal("EUR", payment.GetProperty("currency").GetString());
        Assert.Equal("INV-1", payment.GetProperty("description").GetString());
        Assert.Equal(GoCardlessSamples.MandateId, payment.GetProperty("links").GetProperty("mandate").GetString());
        Assert.Equal(
            GoCardlessSamples.ChargeKey, payment.GetProperty("metadata").GetProperty("chargeKey").GetString());
    }

    /// <summary>A payment GoCardless calls confirmed or paid out is taken, with its id, amount and currency.</summary>
    /// <param name="status">The payment status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("confirmed")]
    [InlineData("paid_out")]
    public async Task ChargeAsync_SettledPayment_Succeeds(string status)
    {
        using var harness = new GatewayHarness();
        GivenAMandate(harness);
        GivenThePaymentIsCreated(harness, status);

        var result = await harness.Gateway.ChargeAsync(Instruction, CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Succeeded, result.Outcome);
        Assert.Equal(GoCardlessSamples.PaymentId, result.TransactionId);
        Assert.Equal(1050, result.AmountMinor);
        Assert.Equal("978", result.Currency);
    }

    /// <summary>A payment that is submitted or whose status is not known is not taken yet.</summary>
    /// <param name="status">The payment status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("pending_customer_approval")]
    [InlineData("submitted")]
    [InlineData("something_new")]
    public async Task ChargeAsync_UnsettledPayment_IsPending(string status)
    {
        using var harness = new GatewayHarness();
        GivenAMandate(harness);
        GivenThePaymentIsCreated(harness, status);

        var result = await harness.Gateway.ChargeAsync(Instruction, CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Pending, result.Outcome);
    }

    /// <summary>A payment that was cancelled, denied, failed or charged back is declined.</summary>
    /// <param name="status">The payment status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("cancelled")]
    [InlineData("customer_approval_denied")]
    [InlineData("failed")]
    [InlineData("charged_back")]
    public async Task ChargeAsync_FailedPayment_IsDeclined(string status)
    {
        using var harness = new GatewayHarness();
        GivenAMandate(harness);
        GivenThePaymentIsCreated(harness, status);

        var result = await harness.Gateway.ChargeAsync(Instruction, CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Declined, result.Outcome);
        Assert.Null(result.TransactionId);
    }

    /// <summary>A mandate that can not be charged is declined without asking GoCardless to take a payment.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChargeAsync_MandateThatCannotBeCharged_IsDeclinedWithoutAPayment()
    {
        using var harness = new GatewayHarness();
        GivenAMandate(harness, "cancelled");

        var result = await harness.Gateway.ChargeAsync(Instruction, CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Declined, result.Outcome);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>A payment GoCardless judges invalid, with HTTP 422, is a decline and not a fault.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChargeAsync_PaymentJudgedInvalid_IsDeclined()
    {
        using var harness = new GatewayHarness();
        GivenAMandate(harness);
        harness.Handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.PaymentsPath,
            HttpStatusCode.UnprocessableEntity,
            GoCardlessSamples.Error("validation_failed", "mandate_is_inactive"));

        var result = await harness.Gateway.ChargeAsync(Instruction, CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Declined, result.Outcome);
        Assert.DoesNotContain(
            harness.Logger.Entries, entry => entry.Message.Contains(GoCardlessSamples.Message, StringComparison.Ordinal));
    }

    /// <summary>A retry that meets its own earlier payment answers that payment instead of charging twice.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChargeAsync_RepeatOfAnEarlierCharge_AnswersTheEarlierPayment()
    {
        using var harness = new GatewayHarness();
        GivenAMandate(harness);
        var conflict = GoCardlessSamples.Error(
            "invalid_api_usage", "idempotent_creation_conflict", GoCardlessSamples.PaymentId);
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.PaymentsPath, HttpStatusCode.Conflict, conflict);
        harness.Handler.Reply(
            HttpMethod.Get, GoCardlessSamples.PaymentPath, HttpStatusCode.OK, GoCardlessSamples.Payment("submitted"));

        var result = await harness.Gateway.ChargeAsync(Instruction, CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Pending, result.Outcome);
        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.PaymentsPath));
    }

    /// <summary>A call that is rate limited is raised, because the charge is not known to have failed.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChargeAsync_RateLimited_IsRaisedAndNotDeclined()
    {
        using var harness = new GatewayHarness();
        GivenAMandate(harness);
        harness.Handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.PaymentsPath,
            HttpStatusCode.TooManyRequests,
            GoCardlessSamples.Error("rate_limit_exceeded"));

        var failure = await Assert.ThrowsAsync<GoCardlessApiException>(
            () => harness.Gateway.ChargeAsync(Instruction, CancellationToken.None));

        Assert.Equal(GoCardlessFailureKind.RateLimited, failure.Kind);
    }

    /// <summary>A mandate of another customer is never charged, and no payment is created.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChargeAsync_MandateOfAnotherCustomer_ThrowsWithoutAPayment()
    {
        using var harness = new GatewayHarness();
        GivenAMandate(harness, customerId: "CU0000OTHER");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.ChargeAsync(Instruction, CancellationToken.None));

        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>A charge in a currency the plugin is not set to charge in is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChargeAsync_OtherCurrency_IsRefusedBeforeAnyCall()
    {
        using var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.ChargeAsync(Instruction with { Currency = "826" }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The charge made under a key is found among the payments of the customer, and reports how it stands.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindChargeAsync_ChargeOnTheFirstPage_ReportsItsOutcome()
    {
        using var harness = new GatewayHarness();
        var page = GoCardlessSamples.PaymentList(
            "null",
            GoCardlessSamples.PaymentObject("failed", "another-key", "PM0000OTHER"),
            GoCardlessSamples.PaymentObject("confirmed"));
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentsPath, HttpStatusCode.OK, page);

        var found = await harness.Gateway.FindChargeAsync(
            GoCardlessSamples.CustomerId, GoCardlessSamples.ChargeKey, CancellationToken.None);

        Assert.True(found.Found);
        Assert.Equal(StoredChargeOutcome.Succeeded, found.Outcome);
        Assert.Equal(GoCardlessSamples.PaymentId, found.TransactionId);
        Assert.Equal(1050, found.AmountMinor);
        Assert.Equal("978", found.Currency);
        Assert.Null(found.ActionUrl);
        var request = Assert.Single(harness.Handler.Requests);
        Assert.Contains("customer=" + GoCardlessSamples.CustomerId, request.Query, StringComparison.Ordinal);
    }

    /// <summary>A charge that is still being submitted is found as pending, with no transaction yet.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindChargeAsync_PendingCharge_IsFoundWithoutATransaction()
    {
        using var harness = new GatewayHarness();
        var page = GoCardlessSamples.PaymentList("null", GoCardlessSamples.PaymentObject("submitted"));
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentsPath, HttpStatusCode.OK, page);

        var found = await harness.Gateway.FindChargeAsync(
            GoCardlessSamples.CustomerId, GoCardlessSamples.ChargeKey, CancellationToken.None);

        Assert.True(found.Found);
        Assert.Equal(StoredChargeOutcome.Pending, found.Outcome);
        Assert.Null(found.TransactionId);
    }

    /// <summary>The search follows the cursor to the next page when the charge is not on the first.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindChargeAsync_ChargeOnTheSecondPage_FollowsTheCursor()
    {
        using var harness = new GatewayHarness();
        var first = GoCardlessSamples.PaymentList(
            "\"CURSOR1\"", GoCardlessSamples.PaymentObject("failed", "another-key", "PM0000OTHER"));
        var second = GoCardlessSamples.PaymentList("null", GoCardlessSamples.PaymentObject("paid_out"));
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentsPath, HttpStatusCode.OK, first);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentsPath, HttpStatusCode.OK, second);

        var found = await harness.Gateway.FindChargeAsync(
            GoCardlessSamples.CustomerId, GoCardlessSamples.ChargeKey, CancellationToken.None);

        Assert.True(found.Found);
        Assert.Equal(StoredChargeOutcome.Succeeded, found.Outcome);
        Assert.Equal(2, harness.Handler.Requests.Count);
        Assert.Contains("after=CURSOR1", harness.Handler.Requests[1].Query, StringComparison.Ordinal);
    }

    /// <summary>A key no payment of the customer carries is answered as not found, once the pages are read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindChargeAsync_NoSuchCharge_IsNotFound()
    {
        using var harness = new GatewayHarness();
        var page = GoCardlessSamples.PaymentList("null", GoCardlessSamples.PaymentObject("failed", null, "PM0000OTHER"));
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentsPath, HttpStatusCode.OK, page);

        var found = await harness.Gateway.FindChargeAsync(
            GoCardlessSamples.CustomerId, GoCardlessSamples.ChargeKey, CancellationToken.None);

        Assert.False(found.Found);
        Assert.Null(found.Outcome);
    }

    /// <summary>
    /// A customer whose payments run past the pages a search reads gets an exception, never "not found", because the
    /// charge may be further on.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindChargeAsync_MorePagesThanASearchReads_Throws()
    {
        using var harness = new GatewayHarness();
        var page = GoCardlessSamples.PaymentList("\"CURSOR\"", GoCardlessSamples.PaymentObject("failed", null, "PM0000OTHER"));
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentsPath, HttpStatusCode.OK, page);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.FindChargeAsync(
                GoCardlessSamples.CustomerId, GoCardlessSamples.ChargeKey, CancellationToken.None));
    }
}
