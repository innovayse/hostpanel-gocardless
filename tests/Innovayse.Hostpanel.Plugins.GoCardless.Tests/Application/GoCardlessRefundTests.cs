using System.Globalization;
using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Application;

/// <summary>
/// Refunds as the host calls them: a settled payment is refunded in its own currency, the host's refund id makes a retry
/// safe, an unreadable refunded total sends nothing, and a refund that did not happen is never reported as done.
/// </summary>
public sealed class GoCardlessRefundTests
{
    /// <summary>The refund id the host stored before the first call.</summary>
    private const string HostRefundId = "9f2c1a7e5b3d4c0f8a6e";

    /// <summary>Sets up a fulfilled billing request and the payment it created on a harness.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="status">The payment status word.</param>
    /// <param name="amountRefunded">The refunded total of the payment as a JSON number, or <see langword="null"/> to leave it out.</param>
    /// <param name="currency">The currency of the payment.</param>
    private static void GivenAPayment(GatewayHarness harness, string status = "confirmed", string? amountRefunded = "0", string currency = "EUR")
    {
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, GoCardlessSamples.BillingRequest("fulfilled"));
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.PaymentPath,
            HttpStatusCode.OK,
            GoCardlessSamples.Payment(status, amountRefunded: amountRefunded, currency: currency));
    }

    /// <summary>Builds a refund instruction for the sample billing request.</summary>
    /// <param name="amountMinor">The amount to refund in minor units.</param>
    /// <param name="alreadyRefundedMinor">What the host has already recorded as refunded.</param>
    /// <param name="refundId">The host's refund id.</param>
    /// <returns>The instruction.</returns>
    private static RefundInstruction Instruction(long amountMinor = 400, long alreadyRefundedMinor = 0, string refundId = HostRefundId)
    {
        return new RefundInstruction(GoCardlessSamples.BillingRequestId, amountMinor, refundId, alreadyRefundedMinor);
    }

    /// <summary>A refund goes to the payment with the new refunded total as the confirmation, the host id as metadata and as the idempotency key, and answers the refund id.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefundsASettledPayment()
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness);
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.RefundsPath, HttpStatusCode.Created, GoCardlessSamples.Refund("created", HostRefundId));

        var reference = await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(GoCardlessSamples.RefundId, reference);
        var sent = harness.Handler.Requests.Single(r => r.Method == HttpMethod.Post);
        var refund = JsonDocument.Parse(sent.Body).RootElement.GetProperty("refunds");
        Assert.Equal(400, refund.GetProperty("amount").GetInt32());
        Assert.Equal(400, refund.GetProperty("total_amount_confirmation").GetInt32());
        Assert.Equal(GoCardlessSamples.PaymentId, refund.GetProperty("links").GetProperty("payment").GetString());
        Assert.Equal(HostRefundId, refund.GetProperty("metadata").GetProperty("refundId").GetString());
        Assert.StartsWith("hostpanel-refund-", sent.Headers["Idempotency-Key"], StringComparison.Ordinal);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, GoCardlessSamples.RefundsPath));
    }

    /// <summary>The confirmation is what GoCardless has refunded plus this amount, so a refund made without knowledge of an earlier one is refused by GoCardless.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_ConfirmsTheTotalIncludingEarlierRefunds()
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness, amountRefunded: "300");
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.RefundsPath, HttpStatusCode.Created, GoCardlessSamples.Refund("created", HostRefundId));

        await harness.Gateway.RefundAsync(Instruction(alreadyRefundedMinor: 300), CancellationToken.None);

        var sent = harness.Handler.Requests.Single(r => r.Method == HttpMethod.Post);
        Assert.Equal(700, JsonDocument.Parse(sent.Body).RootElement.GetProperty("refunds").GetProperty("total_amount_confirmation").GetInt32());
    }

    /// <summary>A second, smaller partial refund is told apart from a retry of the first: the total has not reached the earlier amount plus this one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_ASecondPartialRefundIsNotTakenForARetry()
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness, amountRefunded: "400");
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.RefundsPath, HttpStatusCode.Created, GoCardlessSamples.Refund("created", HostRefundId));

        await harness.Gateway.RefundAsync(Instruction(amountMinor: 100, alreadyRefundedMinor: 400), CancellationToken.None);

        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.RefundsPath));
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, GoCardlessSamples.RefundsPath));
    }

    /// <summary>A retry sees that the total already covers the refund, finds the refund made under the host id and answers its reference without refunding again.</summary>
    /// <param name="alreadyRefundedMinor">What the host recorded before this refund.</param>
    /// <param name="refundedMinor">What GoCardless reports as refunded.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(0L, 400L)]
    [InlineData(400L, 800L)]
    public async Task RefundAsync_ARetryAnswersTheEarlierRefundWithoutRefundingAgain(long alreadyRefundedMinor, long refundedMinor)
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness, amountRefunded: refundedMinor.ToString(CultureInfo.InvariantCulture));
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.RefundsPath,
            HttpStatusCode.OK,
            GoCardlessSamples.RefundList(GoCardlessSamples.RefundObject("paid", HostRefundId)));

        var reference = await harness.Gateway.RefundAsync(Instruction(alreadyRefundedMinor: alreadyRefundedMinor), CancellationToken.None);

        Assert.Equal(GoCardlessSamples.RefundId, reference);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.RefundsPath));
        var list = harness.Handler.Requests.Single(r => r.Path == GoCardlessSamples.RefundsPath);
        Assert.Contains("payment=" + GoCardlessSamples.PaymentId, list.Query, StringComparison.Ordinal);
        Assert.Contains("limit=500", list.Query, StringComparison.Ordinal);
    }

    /// <summary>When the refund list has more pages but the host id is on the first, the earlier refund is the answer.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_FindsTheEarlierRefundOnAPageThatHasMore()
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness, amountRefunded: "400");
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.RefundsPath,
            HttpStatusCode.OK,
            GoCardlessSamples.RefundListWithNextPage(GoCardlessSamples.RefundObject("created", HostRefundId)));

        var reference = await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(GoCardlessSamples.RefundId, reference);
    }

    /// <summary>A total that already covers the refund but no refund carries the host id is not attributed to this refund: it throws and sends nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_ThrowsWhenTheTotalIsReachedButNoRefundCarriesTheHostId()
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness, amountRefunded: "400");
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.RefundsPath,
            HttpStatusCode.OK,
            GoCardlessSamples.RefundList(GoCardlessSamples.RefundObject("paid", "another-id", "RF0000OTHER")));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Contains("no refund carries", ex.Message, StringComparison.Ordinal);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.RefundsPath));
    }

    /// <summary>When the refund list has more pages and the host id is not on the first, the retry fails closed instead of risking a second refund.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_FailsClosedWhenTheRefundListHasMorePages()
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness, amountRefunded: "400");
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.RefundsPath,
            HttpStatusCode.OK,
            GoCardlessSamples.RefundListWithNextPage(GoCardlessSamples.RefundObject("paid", "another-id", "RF0000OTHER")));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Contains("more refunds", ex.Message, StringComparison.Ordinal);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.RefundsPath));
    }

    /// <summary>An earlier refund under the host id that did not happen (bounced) is not the answer of a retry.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_AnEarlierRefundThatBouncedIsNotTheAnswer()
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness, amountRefunded: "400");
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.RefundsPath,
            HttpStatusCode.OK,
            GoCardlessSamples.RefundList(GoCardlessSamples.RefundObject("bounced", HostRefundId, "RF0000BOUNCED")));

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.RefundsPath));
    }

    /// <summary>A refunded total that is missing, negative or too large cannot be read: the refund throws and nothing is sent, not even a look at the refund list.</summary>
    /// <param name="amountRefunded">The refunded total as a JSON number, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("-1")]
    [InlineData("2147483648")]
    public async Task RefundAsync_ThrowsAndSendsNothingWhenTheRefundedTotalCannotBeRead(string? amountRefunded)
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness, amountRefunded: amountRefunded);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Contains("refunded total", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post || r.Path == GoCardlessSamples.RefundsPath);
    }

    /// <summary>A new refunded total that GoCardless cannot hold is refused before anything is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_ThrowsWhenTheNewRefundedTotalIsTooLarge()
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness, amountRefunded: "2147483600");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction(amountMinor: 200, alreadyRefundedMinor: int.MaxValue), CancellationToken.None));

        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.RefundsPath));
    }

    /// <summary>A payment that is not confirmed or paid out is refused here, and no refund call is made.</summary>
    /// <param name="status">The payment status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("pending_customer_approval")]
    [InlineData("pending_submission")]
    [InlineData("submitted")]
    [InlineData("cancelled")]
    [InlineData("failed")]
    [InlineData("charged_back")]
    public async Task RefundAsync_RefusesAPaymentThatIsNotSettled(string status)
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness, status);

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.RefundsPath));
    }

    /// <summary>A billing request that is not fulfilled holds no payment to refund, and the payment is not read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefusesABillingRequestThatIsNotFulfilled()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, GoCardlessSamples.BillingRequest("pending", null));

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>An answer for another billing request or another payment is refused, and no refund call is made.</summary>
    /// <param name="otherBillingRequest">Whether the billing request answer is for another one; otherwise the payment answer is.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RefundAsync_RefusesAnAnswerForAnotherResource(bool otherBillingRequest)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            GoCardlessSamples.BillingRequestPath,
            HttpStatusCode.OK,
            GoCardlessSamples.BillingRequest("fulfilled", id: otherBillingRequest ? "BRQ0000OTHER" : GoCardlessSamples.BillingRequestId));
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentPath, HttpStatusCode.OK, GoCardlessSamples.Payment("confirmed", id: "PM0000OTHER"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.RefundsPath));
    }

    /// <summary>A payment in a currency the plugin does not settle in is refused with a message of its own, apart from the not-settled one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefusesAPaymentInAnUnknownCurrencyWithItsOwnMessage()
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness, currency: "AMD");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Contains("currency", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("not confirmed", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>A refund in a status that moves, or has moved, money back is answered with its reference.</summary>
    /// <param name="status">The refund status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("created")]
    [InlineData("pending_submission")]
    [InlineData("submitted")]
    [InlineData("paid")]
    public async Task RefundAsync_AcceptsARefundThatMovesMoneyBack(string status)
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness);
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.RefundsPath, HttpStatusCode.Created, GoCardlessSamples.Refund(status, HostRefundId));

        var reference = await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(GoCardlessSamples.RefundId, reference);
    }

    /// <summary>A refund GoCardless reports as cancelled, bounced, returned or in an unknown status is raised, never answered as a reference.</summary>
    /// <param name="status">The refund status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("cancelled")]
    [InlineData("bounced")]
    [InlineData("funds_returned")]
    [InlineData("something_new")]
    public async Task RefundAsync_RaisesWhenTheRefundDidNotHappen(string status)
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness);
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.RefundsPath, HttpStatusCode.Created, GoCardlessSamples.Refund(status, HostRefundId));

        await Assert.ThrowsAsync<GoCardlessApiException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));
    }

    /// <summary>A refund GoCardless refuses (for instance because the confirmation no longer matches) is raised and reveals neither the token nor the free text.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RaisesARefusalWithoutLeaking()
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness);
        harness.Handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.RefundsPath,
            HttpStatusCode.UnprocessableEntity,
            GoCardlessSamples.Error("validation_failed", "total_amount_confirmation_invalid"));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, ex.HttpStatus);
        Assert.Equal("total_amount_confirmation_invalid", ex.Reason);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(GoCardlessSamples.Message, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>An idempotency conflict on a refund is raised, not followed: a retry goes through the refunded total and the refund list instead.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RaisesAnIdempotencyConflict()
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness);
        harness.Handler.Reply(
            HttpMethod.Post,
            GoCardlessSamples.RefundsPath,
            HttpStatusCode.Conflict,
            GoCardlessSamples.Error("invalid_state", GoCardlessApiException.IdempotentCreationConflict, GoCardlessSamples.RefundId));

        var ex = await Assert.ThrowsAsync<GoCardlessApiException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Equal(HttpStatusCode.Conflict, ex.HttpStatus);
    }

    /// <summary>Two refunds with different host ids send different idempotency keys.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_GivesAnotherRefundAnotherKey()
    {
        var harness = new GatewayHarness();
        GivenAPayment(harness);
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.RefundsPath, HttpStatusCode.Created, GoCardlessSamples.Refund());

        await harness.Gateway.RefundAsync(Instruction(refundId: "a"), CancellationToken.None);
        await harness.Gateway.RefundAsync(Instruction(refundId: "b"), CancellationToken.None);

        var keys = harness.Handler.Requests.Where(r => r.Method == HttpMethod.Post).Select(r => r.Headers["Idempotency-Key"]).ToArray();
        Assert.Equal(2, keys.Distinct().Count());
    }

    /// <summary>Arguments that make no sense are refused before any call.</summary>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="alreadyRefundedMinor">What the host already recorded as refunded.</param>
    /// <param name="refundId">The host's refund id.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(0L, 0L, HostRefundId)]
    [InlineData(-1L, 0L, HostRefundId)]
    [InlineData(int.MaxValue + 1L, 0L, HostRefundId)]
    [InlineData(100L, -1L, HostRefundId)]
    [InlineData(100L, int.MaxValue + 1L, HostRefundId)]
    [InlineData(100L, 0L, " ")]
    public async Task RefundAsync_RefusesBadArgumentsBeforeAnyCall(long amountMinor, long alreadyRefundedMinor, string refundId)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => harness.Gateway.RefundAsync(Instruction(amountMinor, alreadyRefundedMinor, refundId), CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A missing instruction and a blank order id are refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefusesAMissingInstructionAndABlankOrderId()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentNullException>(() => harness.Gateway.RefundAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.RefundAsync(new RefundInstruction(" ", 100, HostRefundId, 0), CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The overload without a refund id is not supported, because a repeat could not be told from a new refund, and sends nothing.</summary>
    [Fact]
    public async Task RefundAsync_WithoutARefundIdIsNotSupported()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<NotSupportedException>(() => harness.Gateway.RefundAsync(GoCardlessSamples.BillingRequestId, 400, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }
}
