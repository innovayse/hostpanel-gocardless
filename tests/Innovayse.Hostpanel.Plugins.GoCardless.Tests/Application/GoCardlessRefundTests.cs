using System.Globalization;
using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions.Enums;
using Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Application;

/// <summary>
/// Refunds as the host calls them: a settled payment is refunded in its own currency, the host's refund id makes a
/// retry safe, an unreadable refunded total sends nothing, and a refund that did not happen is never reported as done.
/// </summary>
public sealed class GoCardlessRefundTests
{
    /// <summary>The refund id the host stored before the first call.</summary>
    private const string HostRefundId = "9f2c1a7e5b3d4c0f8a6e";

    /// <summary>Sets up a fulfilled billing request and the payment it created on a harness.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="status">The payment status word.</param>
    /// <param name="amountRefunded">
    /// The refunded total as a JSON number, or <see langword="null"/> to leave it out.
    /// </param>
    /// <param name="currency">The currency of the payment.</param>
    private static void GivenAPayment(
        GatewayHarness harness, string status = "confirmed", string? amountRefunded = "0", string currency = "EUR")
    {
        var billingRequest = GoCardlessSamples.BillingRequest("fulfilled");
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, billingRequest);
        var payment = GoCardlessSamples.Payment(status, amountRefunded: amountRefunded, currency: currency);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentPath, HttpStatusCode.OK, payment);
    }

    /// <summary>Sets up the answer the refund create call gives.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="status">The refund status word.</param>
    private static void GivenTheRefundIsCreated(GatewayHarness harness, string status = "created")
    {
        var refund = GoCardlessSamples.Refund(status, HostRefundId);
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.RefundsPath, HttpStatusCode.Created, refund);
    }

    /// <summary>Builds a refund instruction for the sample billing request.</summary>
    /// <param name="amountMinor">The amount to refund in minor units.</param>
    /// <param name="alreadyRefundedMinor">What the host has already recorded as refunded.</param>
    /// <param name="refundId">The host's refund id.</param>
    /// <returns>The instruction.</returns>
    private static RefundInstruction Instruction(
        long amountMinor = 400, long alreadyRefundedMinor = 0, string refundId = HostRefundId)
    {
        return new RefundInstruction(GoCardlessSamples.BillingRequestId, amountMinor, refundId, alreadyRefundedMinor);
    }

    /// <summary>Tells whether a harness sent any refund call or looked at the refund list.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns><see langword="true"/> when a refund was created or the refunds were listed.</returns>
    private static bool TouchedRefunds(GatewayHarness harness)
    {
        return harness.Handler.Requests.Any(r => r.Path == GoCardlessSamples.RefundsPath);
    }

    /// <summary>Refunds the sample instruction on a settled payment.</summary>
    /// <param name="harness">The harness the refund runs on, which the caller inspects afterwards.</param>
    /// <param name="status">The payment status.</param>
    /// <returns>The reference the gateway answered.</returns>
    private static async Task<string> RefundSettledAsync(GatewayHarness harness, string status)
    {
        GivenAPayment(harness, status);
        GivenTheRefundIsCreated(harness);

        return await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);
    }

    /// <summary>Refunds the sample instruction as a retry of a refund that GoCardless already made.</summary>
    /// <param name="harness">The harness the retry runs on, which the caller inspects afterwards.</param>
    /// <param name="alreadyRefundedMinor">What the host recorded before this refund.</param>
    /// <param name="refundedMinor">What GoCardless reports as refunded.</param>
    /// <returns>The reference the gateway answered.</returns>
    private static async Task<string> RetryAsync(GatewayHarness harness, long alreadyRefundedMinor, long refundedMinor)
    {
        GivenAPayment(harness, amountRefunded: refundedMinor.ToString(CultureInfo.InvariantCulture));
        var list = GoCardlessSamples.RefundList(GoCardlessSamples.RefundObject("paid", HostRefundId));
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.RefundsPath, HttpStatusCode.OK, list);

        return await harness.Gateway.RefundAsync(
            Instruction(alreadyRefundedMinor: alreadyRefundedMinor), CancellationToken.None);
    }

    /// <summary>Gets the refund call GoCardless received.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The one call that created a refund.</returns>
    private static RecordedRequest SentRefund(GatewayHarness harness)
    {
        return harness.Handler.Requests.Single(r => r.Method == HttpMethod.Post);
    }

    /// <summary>Reads the refund resource out of the body of the refund call GoCardless received.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The <c>refunds</c> member of the body.</returns>
    private static JsonElement SentRefundBody(GatewayHarness harness)
    {
        return JsonDocument.Parse(SentRefund(harness).Body).RootElement.GetProperty("refunds");
    }

    /// <summary>A refund of a confirmed or paid out payment answers the reference of the refund.</summary>
    /// <param name="status">The payment status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("confirmed")]
    [InlineData("paid_out")]
    public async Task RefundAsync_SettledPayment_AnswersTheRefundReference(string status)
    {
        using var harness = new GatewayHarness();
        var reference = await RefundSettledAsync(harness, status);

        Assert.Equal(GoCardlessSamples.RefundId, reference);
    }

    /// <summary>A refund of a settled payment sends the amount to refund.</summary>
    /// <param name="status">The payment status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("confirmed")]
    [InlineData("paid_out")]
    public async Task RefundAsync_SettledPayment_SendsTheAmount(string status)
    {
        using var harness = new GatewayHarness();
        await RefundSettledAsync(harness, status);

        Assert.Equal(400, SentRefundBody(harness).GetProperty("amount").GetInt32());
    }

    /// <summary>A refund of a settled payment confirms the refunded total it expects afterwards.</summary>
    /// <param name="status">The payment status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("confirmed")]
    [InlineData("paid_out")]
    public async Task RefundAsync_SettledPayment_ConfirmsTheNewTotal(string status)
    {
        using var harness = new GatewayHarness();
        await RefundSettledAsync(harness, status);

        Assert.Equal(400, SentRefundBody(harness).GetProperty("total_amount_confirmation").GetInt32());
    }

    /// <summary>A refund of a settled payment is linked to that payment.</summary>
    /// <param name="status">The payment status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("confirmed")]
    [InlineData("paid_out")]
    public async Task RefundAsync_SettledPayment_LinksTheRefundToThePayment(string status)
    {
        using var harness = new GatewayHarness();
        await RefundSettledAsync(harness, status);

        var links = SentRefundBody(harness).GetProperty("links");
        Assert.Equal(GoCardlessSamples.PaymentId, links.GetProperty("payment").GetString());
    }

    /// <summary>A refund of a settled payment keeps the host's refund id in its metadata.</summary>
    /// <param name="status">The payment status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("confirmed")]
    [InlineData("paid_out")]
    public async Task RefundAsync_SettledPayment_KeepsTheHostRefundIdInTheMetadata(string status)
    {
        using var harness = new GatewayHarness();
        await RefundSettledAsync(harness, status);

        var metadata = SentRefundBody(harness).GetProperty("metadata");
        Assert.Equal(HostRefundId, metadata.GetProperty("refundId").GetString());
    }

    /// <summary>A refund of a settled payment sends the SHA-256 digest of the host's refund id as its key.</summary>
    /// <param name="status">The payment status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("confirmed")]
    [InlineData("paid_out")]
    public async Task RefundAsync_SettledPayment_SendsTheDigestOfTheHostRefundIdAsTheKey(string status)
    {
        using var harness = new GatewayHarness();
        await RefundSettledAsync(harness, status);

        Assert.Equal(
            "hostpanel-refund-24d6456edf86c59d8f70d325540d95fef0e586ff9873ae247c371cc4405bff12",
            SentRefund(harness).Headers["Idempotency-Key"]);
    }

    /// <summary>A first refund does not look at the refund list.</summary>
    /// <param name="status">The payment status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("confirmed")]
    [InlineData("paid_out")]
    public async Task RefundAsync_SettledPayment_DoesNotListRefunds(string status)
    {
        using var harness = new GatewayHarness();
        await RefundSettledAsync(harness, status);

        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, GoCardlessSamples.RefundsPath));
    }

    /// <summary>The confirmation is what GoCardless has refunded plus this amount.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_EarlierRefunds_ConfirmsTheTotalIncludingThem()
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness, amountRefunded: "300");
        GivenTheRefundIsCreated(harness);

        await harness.Gateway.RefundAsync(Instruction(alreadyRefundedMinor: 300), CancellationToken.None);

        var sent = harness.Handler.Requests.Single(r => r.Method == HttpMethod.Post);
        var refund = JsonDocument.Parse(sent.Body).RootElement.GetProperty("refunds");
        Assert.Equal(700, refund.GetProperty("total_amount_confirmation").GetInt32());
    }

    /// <summary>A second, smaller partial refund is told apart from a retry of the first.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_SecondPartialRefund_IsNotTakenForARetry()
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness, amountRefunded: "400");
        GivenTheRefundIsCreated(harness);

        await harness.Gateway.RefundAsync(
            Instruction(amountMinor: 100, alreadyRefundedMinor: 400), CancellationToken.None);

        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.RefundsPath));
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, GoCardlessSamples.RefundsPath));
    }

    /// <summary>A retry whose total already covers the refund answers the reference of the earlier refund.</summary>
    /// <param name="alreadyRefundedMinor">What the host recorded before this refund.</param>
    /// <param name="refundedMinor">What GoCardless reports as refunded.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(0L, 400L)]
    [InlineData(400L, 800L)]
    public async Task RefundAsync_RetryAfterSuccess_AnswersTheEarlierRefund(
        long alreadyRefundedMinor, long refundedMinor)
    {
        using var harness = new GatewayHarness();
        var reference = await RetryAsync(harness, alreadyRefundedMinor, refundedMinor);

        Assert.Equal(GoCardlessSamples.RefundId, reference);
    }

    /// <summary>A retry whose total already covers the refund does not refund again.</summary>
    /// <param name="alreadyRefundedMinor">What the host recorded before this refund.</param>
    /// <param name="refundedMinor">What GoCardless reports as refunded.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(0L, 400L)]
    [InlineData(400L, 800L)]
    public async Task RefundAsync_RetryAfterSuccess_DoesNotRefundAgain(long alreadyRefundedMinor, long refundedMinor)
    {
        using var harness = new GatewayHarness();
        await RetryAsync(harness, alreadyRefundedMinor, refundedMinor);

        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.RefundsPath));
    }

    /// <summary>A retry looks for the earlier refund among the refunds of the payment.</summary>
    /// <param name="alreadyRefundedMinor">What the host recorded before this refund.</param>
    /// <param name="refundedMinor">What GoCardless reports as refunded.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(0L, 400L)]
    [InlineData(400L, 800L)]
    public async Task RefundAsync_RetryAfterSuccess_ListsTheRefundsOfThePayment(
        long alreadyRefundedMinor, long refundedMinor)
    {
        using var harness = new GatewayHarness();
        await RetryAsync(harness, alreadyRefundedMinor, refundedMinor);

        var listed = harness.Handler.Requests.Single(r => r.Path == GoCardlessSamples.RefundsPath);
        Assert.Contains("payment=" + GoCardlessSamples.PaymentId, listed.Query, StringComparison.Ordinal);
    }

    /// <summary>A retry asks for the largest page of refunds GoCardless gives.</summary>
    /// <param name="alreadyRefundedMinor">What the host recorded before this refund.</param>
    /// <param name="refundedMinor">What GoCardless reports as refunded.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(0L, 400L)]
    [InlineData(400L, 800L)]
    public async Task RefundAsync_RetryAfterSuccess_AsksForTheLargestPage(long alreadyRefundedMinor, long refundedMinor)
    {
        using var harness = new GatewayHarness();
        await RetryAsync(harness, alreadyRefundedMinor, refundedMinor);

        var listed = harness.Handler.Requests.Single(r => r.Path == GoCardlessSamples.RefundsPath);
        Assert.Contains("limit=500", listed.Query, StringComparison.Ordinal);
    }

    /// <summary>
    /// When the refund list has more pages but the host id is on the first, the earlier refund is the answer.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_EarlierRefundOnAPageWithMore_AnswersIt()
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness, amountRefunded: "400");
        var list = GoCardlessSamples.RefundListWithNextPage(GoCardlessSamples.RefundObject("created", HostRefundId));
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.RefundsPath, HttpStatusCode.OK, list);

        var reference = await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(GoCardlessSamples.RefundId, reference);
    }

    /// <summary>
    /// A total that already covers the refund but no refund carries the host id is not attributed to this refund: it
    /// throws and sends no new refund.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_TotalReachedWithoutTheHostId_ThrowsAndSendsNothing()
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness, amountRefunded: "400");
        var list = GoCardlessSamples.RefundList(GoCardlessSamples.RefundObject("paid", "another-id", "RF0000OTHER"));
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.RefundsPath, HttpStatusCode.OK, list);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Contains("no refund carries", ex.Message, StringComparison.Ordinal);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.RefundsPath));
    }

    /// <summary>
    /// When the refund list has more pages and the host id is not on the first, the retry fails closed.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_HostIdNotOnTheFirstOfSeveralPages_FailsClosed()
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness, amountRefunded: "400");
        var other = GoCardlessSamples.RefundObject("paid", "another-id", "RF0000OTHER");
        var list = GoCardlessSamples.RefundListWithNextPage(other);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.RefundsPath, HttpStatusCode.OK, list);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Contains("more refunds", ex.Message, StringComparison.Ordinal);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.RefundsPath));
    }

    /// <summary>
    /// An earlier refund under the host id that did not happen (bounced) is not the answer of a retry.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_EarlierRefundBounced_IsNotTheAnswer()
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness, amountRefunded: "400");
        var list = GoCardlessSamples.RefundList(
            GoCardlessSamples.RefundObject("bounced", HostRefundId, "RF0000BOUNCED"));
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.RefundsPath, HttpStatusCode.OK, list);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Contains("no refund carries", ex.Message, StringComparison.Ordinal);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.RefundsPath));
    }

    /// <summary>
    /// A refunded total that is missing, negative or too large cannot be read: the refund throws and sends nothing, not
    /// even a look at the refund list.
    /// </summary>
    /// <param name="amountRefunded">The refunded total as a JSON number, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("-1")]
    [InlineData("2147483648")]
    public async Task RefundAsync_UnreadableRefundedTotal_ThrowsAndSendsNothing(string? amountRefunded)
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness, amountRefunded: amountRefunded);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Contains("refunded total", ex.Message, StringComparison.Ordinal);
        Assert.False(TouchedRefunds(harness));
    }

    /// <summary>A new refunded total that GoCardless cannot hold is refused before anything is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_NewTotalTooLarge_ThrowsAndSendsNothing()
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness, amountRefunded: "2147483600");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(
                Instruction(amountMinor: 200, alreadyRefundedMinor: int.MaxValue), CancellationToken.None));

        Assert.Contains("more than GoCardless can hold", ex.Message, StringComparison.Ordinal);
        Assert.False(TouchedRefunds(harness));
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
    public async Task RefundAsync_UnsettledPayment_Refuses(string status)
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness, status);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Contains("not confirmed or paid out", ex.Message, StringComparison.Ordinal);
        Assert.False(TouchedRefunds(harness));
    }

    /// <summary>
    /// A billing request that is not fulfilled holds no payment to refund, and the payment is not read.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_BillingRequestNotFulfilled_RefusesWithoutReadingAPayment()
    {
        using var harness = new GatewayHarness();
        var billingRequest = GoCardlessSamples.BillingRequest("pending", null);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, billingRequest);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Contains("no payment yet", ex.Message, StringComparison.Ordinal);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// An answer for another billing request is refused before the payment is read, and no refund call is made.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_AnswerForAnotherBillingRequest_RefusesBeforeReadingAPayment()
    {
        using var harness = new GatewayHarness();
        var answer = GoCardlessSamples.BillingRequest("fulfilled", id: "BRQ0000OTHER");
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, answer);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Contains("billing request that was asked for", ex.Message, StringComparison.Ordinal);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>An answer for another payment is refused after both reads, and no refund call is made.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_AnswerForAnotherPayment_RefusesAfterBothReads()
    {
        using var harness = new GatewayHarness();
        var billingRequest = GoCardlessSamples.BillingRequest("fulfilled");
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.BillingRequestPath, HttpStatusCode.OK, billingRequest);
        var payment = GoCardlessSamples.Payment("confirmed", id: "PM0000OTHER");
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.PaymentPath, HttpStatusCode.OK, payment);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Contains("payment that was asked for", ex.Message, StringComparison.Ordinal);
        Assert.Equal(2, harness.Handler.Requests.Count);
    }

    /// <summary>A payment in a currency the plugin does not settle in is refused with a message of its own.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_UnknownCurrency_RefusesWithItsOwnMessage()
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness, currency: "AMD");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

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
    public async Task RefundAsync_RefundThatMovesMoneyBack_ReturnsItsReference(string status)
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness);
        GivenTheRefundIsCreated(harness, status);

        var reference = await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(GoCardlessSamples.RefundId, reference);
    }

    /// <summary>Runs the sample refund, which must raise a failure.</summary>
    /// <typeparam name="TException">The failure the refund must raise.</typeparam>
    /// <param name="harness">The harness.</param>
    /// <returns>The failure the refund raised.</returns>
    private static Task<TException> RefundRaisingAsync<TException>(GatewayHarness harness)
        where TException : Exception
    {
        return Assert.ThrowsAsync<TException>(
            () => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));
    }

    /// <summary>
    /// A refund request that times out, or cannot reach GoCardless, is raised with its own kind and never reported as
    /// done, though GoCardless may have made the refund: the host's retry finds it through the refunded total. Neither
    /// the token nor the detail of the connection fault is revealed.
    /// </summary>
    /// <param name="kind">The name of the kind of failure.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(nameof(GoCardlessFailureKind.Timeout))]
    [InlineData(nameof(GoCardlessFailureKind.Transport))]
    public async Task RefundAsync_RefundRequestTimesOutOrFails_Raises(string kind)
    {
        var expected = Enum.Parse<GoCardlessFailureKind>(kind);
        using var harness = new GatewayHarness();
        GivenAPayment(harness);
        harness.Handler.Interrupt(HttpMethod.Post, GoCardlessSamples.RefundsPath, FakeInterruptions.Of(expected));

        var ex = await RefundRaisingAsync<GoCardlessApiException>(harness);

        Assert.Equal(expected, ex.Kind);
        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.RefundsPath));
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(FakeInterruptions.ConnectionDetail, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A refund GoCardless reports as cancelled, bounced, returned or in an unknown status is raised as a rejection,
    /// never answered as a reference.
    /// </summary>
    /// <param name="status">The refund status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("cancelled")]
    [InlineData("bounced")]
    [InlineData("funds_returned")]
    [InlineData("something_new")]
    public async Task RefundAsync_RefundThatDidNotHappen_RaisesRefundNotDone(string status)
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness);
        GivenTheRefundIsCreated(harness, status);

        var ex = await RefundRaisingAsync<GoCardlessRejectedException>(harness);

        Assert.Equal(GoCardlessRejection.RefundNotDone, ex.Rejection);
    }

    /// <summary>A refund that did not happen is logged as a warning that names the payment and the status.</summary>
    /// <param name="status">The refund status word.</param>
    /// <param name="named">The status as the warning names it.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("cancelled", "Cancelled")]
    [InlineData("bounced", "Bounced")]
    [InlineData("funds_returned", "FundsReturned")]
    [InlineData("something_new", "Unknown")]
    public async Task RefundAsync_RefundThatDidNotHappen_WarnsWithThePaymentAndTheStatus(string status, string named)
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness);
        GivenTheRefundIsCreated(harness, status);

        await RefundRaisingAsync<GoCardlessRejectedException>(harness);

        var warning = Assert.Single(harness.Logger.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains(GoCardlessSamples.PaymentId, warning.Message, StringComparison.Ordinal);
        Assert.Contains(named, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>A refund GoCardless refuses is raised with the status, kind and reason of the refusal.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_VendorRefusal_RaisesWithTheStatusKindAndReason()
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness);
        var refusal = GoCardlessSamples.Error("validation_failed", "total_amount_confirmation_invalid");
        harness.Handler.Reply(
            HttpMethod.Post, GoCardlessSamples.RefundsPath, HttpStatusCode.UnprocessableEntity, refusal);

        var ex = await RefundRaisingAsync<GoCardlessApiException>(harness);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, ex.HttpStatus);
        Assert.Equal(GoCardlessFailureKind.VendorError, ex.Kind);
        Assert.Equal("total_amount_confirmation_invalid", ex.Reason);
    }

    /// <summary>A refund GoCardless refuses reveals neither the token nor the free text of the refusal.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_VendorRefusal_RevealsNeitherTheTokenNorTheFreeText()
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness);
        var refusal = GoCardlessSamples.Error("validation_failed", "total_amount_confirmation_invalid");
        harness.Handler.Reply(
            HttpMethod.Post, GoCardlessSamples.RefundsPath, HttpStatusCode.UnprocessableEntity, refusal);

        var ex = await RefundRaisingAsync<GoCardlessApiException>(harness);

        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(GoCardlessSamples.Message, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// An idempotency conflict on a refund continues with the earlier refund GoCardless names, which is fetched and
    /// answered, and no second refund is created.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_IdempotencyConflict_AnswersTheEarlierRefund()
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness);
        var conflict = GoCardlessSamples.Error(
            "invalid_state", GoCardlessErrorCodes.IdempotentCreationConflict, GoCardlessSamples.RefundId);
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.RefundsPath, HttpStatusCode.Conflict, conflict);
        var earlier = GoCardlessSamples.Refund("paid", HostRefundId);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.RefundPath, HttpStatusCode.OK, earlier);

        var reference = await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(GoCardlessSamples.RefundId, reference);
        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.RefundsPath));
        Assert.Equal(1, harness.Handler.Count(HttpMethod.Get, GoCardlessSamples.RefundPath));
    }

    /// <summary>
    /// An earlier refund that an idempotency conflict names but that did not happen is raised as a rejection, never
    /// answered as a reference.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_IdempotencyConflictWithARefundThatDidNotHappen_RaisesRefundNotDone()
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness);
        var conflict = GoCardlessSamples.Error(
            "invalid_state", GoCardlessErrorCodes.IdempotentCreationConflict, GoCardlessSamples.RefundId);
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.RefundsPath, HttpStatusCode.Conflict, conflict);
        var earlier = GoCardlessSamples.Refund("cancelled", HostRefundId);
        harness.Handler.Reply(HttpMethod.Get, GoCardlessSamples.RefundPath, HttpStatusCode.OK, earlier);

        var ex = await RefundRaisingAsync<GoCardlessRejectedException>(harness);

        Assert.Equal(GoCardlessRejection.RefundNotDone, ex.Rejection);
    }

    /// <summary>A conflict that is not an idempotency conflict is raised, not followed.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_OtherConflict_IsRaisedNotFollowed()
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness);
        var conflict = GoCardlessSamples.Error("invalid_state", "resource_in_use", GoCardlessSamples.RefundId);
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.RefundsPath, HttpStatusCode.Conflict, conflict);

        var ex = await RefundRaisingAsync<GoCardlessApiException>(harness);

        Assert.Equal(HttpStatusCode.Conflict, ex.HttpStatus);
        Assert.Equal(GoCardlessFailureKind.VendorError, ex.Kind);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, GoCardlessSamples.RefundPath));
    }

    /// <summary>
    /// A refund call that GoCardless answers with 429 or a 5xx status is raised with its own kind and never reported as
    /// done; the host's retry finds the refund through the refunded total if GoCardless made it.
    /// </summary>
    /// <param name="status">The HTTP status of the answer.</param>
    /// <param name="kind">The name of the kind the status must raise.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, nameof(GoCardlessFailureKind.RateLimited))]
    [InlineData(HttpStatusCode.InternalServerError, nameof(GoCardlessFailureKind.ServerError))]
    [InlineData(HttpStatusCode.ServiceUnavailable, nameof(GoCardlessFailureKind.ServerError))]
    public async Task RefundAsync_RateLimitedOrServerFault_RaisesItsKind(HttpStatusCode status, string kind)
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness);
        var refusal = GoCardlessSamples.Error("gocardless", "refused");
        harness.Handler.Reply(HttpMethod.Post, GoCardlessSamples.RefundsPath, status, refusal);

        var ex = await RefundRaisingAsync<GoCardlessApiException>(harness);

        Assert.Equal(Enum.Parse<GoCardlessFailureKind>(kind), ex.Kind);
        Assert.Equal(status, ex.HttpStatus);
        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.RefundsPath));
    }

    /// <summary>
    /// A refund whose answer body breaks while it is read, after the headers arrived, is raised as a transport failure
    /// without an inner exception and never reported as done, though GoCardless may have made the refund.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_BodyReadBreaks_RaisesTransport()
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness);
        harness.Handler.ReplyWith(
            HttpMethod.Post,
            GoCardlessSamples.RefundsPath,
            new FakeReply(HttpStatusCode.Created, string.Empty, BodyReadFails: true));

        var ex = await RefundRaisingAsync<GoCardlessApiException>(harness);

        Assert.Equal(GoCardlessFailureKind.Transport, ex.Kind);
        Assert.Null(ex.InnerException);
        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, GoCardlessSamples.RefundsPath));
        Assert.DoesNotContain(FakeInterruptions.ConnectionDetail, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// The same instruction sent again sends the same idempotency key, the digest of the host's refund id.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_SameInstructionResent_SendsTheSameKey()
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness);
        GivenTheRefundIsCreated(harness);

        await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);
        await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        var keys = harness.Handler.Requests
            .Where(r => r.Method == HttpMethod.Post)
            .Select(r => r.Headers["Idempotency-Key"])
            .ToArray();
        var expected = GoCardlessRequestIds.ForRefund(HostRefundId);
        Assert.Equal(new[] { expected, expected }, keys);
    }

    /// <summary>Two refunds with different host ids send different idempotency keys.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_DifferentRefundIds_SendDifferentKeys()
    {
        using var harness = new GatewayHarness();
        GivenAPayment(harness);
        harness.Handler.Reply(
            HttpMethod.Post, GoCardlessSamples.RefundsPath, HttpStatusCode.Created, GoCardlessSamples.Refund());

        await harness.Gateway.RefundAsync(Instruction(refundId: "a"), CancellationToken.None);
        await harness.Gateway.RefundAsync(Instruction(refundId: "b"), CancellationToken.None);

        var keys = harness.Handler.Requests
            .Where(r => r.Method == HttpMethod.Post)
            .Select(r => r.Headers["Idempotency-Key"])
            .ToArray();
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
    public async Task RefundAsync_BadArguments_RefuseBeforeAnyCall(
        long amountMinor, long alreadyRefundedMinor, string refundId)
    {
        using var harness = new GatewayHarness();

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => harness.Gateway.RefundAsync(
                Instruction(amountMinor, alreadyRefundedMinor, refundId), CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A missing instruction and a blank order id are refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_MissingInstructionOrBlankOrderId_RefusesBeforeAnyCall()
    {
        using var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => harness.Gateway.RefundAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.RefundAsync(
                new RefundInstruction(" ", 100, HostRefundId, 0), CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The overload without a refund id is not supported, because a repeat could not be told from a new refund. The
    /// plugin does not implement it, so the contract's default body refuses it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_NoRefundId_IsNotSupportedAndSendsNothing()
    {
        using var harness = new GatewayHarness();

        IPaymentPlugin plugin = harness.Gateway;

        await Assert.ThrowsAsync<NotSupportedException>(
            () => plugin.RefundAsync(GoCardlessSamples.BillingRequestId, 400, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }
}
