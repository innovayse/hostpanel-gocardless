using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Domain;

/// <summary>Reading GoCardless's status words: a word is never read as something it is not.</summary>
public sealed class GoCardlessStatusWordsTests
{
    /// <summary>Every payment status word reads into its own member.</summary>
    [Fact]
    public void Parse_PaymentStatusWord_ReadsEveryStatus()
    {
        var unknown = GoCardlessPaymentStatus.Unknown;

        Assert.Equal(
            GoCardlessPaymentStatus.PendingCustomerApproval,
            GoCardlessStatusWords.Parse("pending_customer_approval", unknown));
        Assert.Equal(
            GoCardlessPaymentStatus.PendingSubmission, GoCardlessStatusWords.Parse("pending_submission", unknown));
        Assert.Equal(GoCardlessPaymentStatus.Submitted, GoCardlessStatusWords.Parse("submitted", unknown));
        Assert.Equal(GoCardlessPaymentStatus.Confirmed, GoCardlessStatusWords.Parse("confirmed", unknown));
        Assert.Equal(GoCardlessPaymentStatus.PaidOut, GoCardlessStatusWords.Parse("paid_out", unknown));
        Assert.Equal(GoCardlessPaymentStatus.Cancelled, GoCardlessStatusWords.Parse("cancelled", unknown));
        Assert.Equal(
            GoCardlessPaymentStatus.CustomerApprovalDenied,
            GoCardlessStatusWords.Parse("customer_approval_denied", unknown));
        Assert.Equal(GoCardlessPaymentStatus.Failed, GoCardlessStatusWords.Parse("failed", unknown));
        Assert.Equal(GoCardlessPaymentStatus.ChargedBack, GoCardlessStatusWords.Parse("charged_back", unknown));
    }

    /// <summary>Billing request and refund status words read into their own members too.</summary>
    [Fact]
    public void Parse_BillingRequestOrRefundWord_ReadsItsMember()
    {
        var unknownRequest = GoCardlessBillingRequestStatus.Unknown;
        var unknownRefund = GoCardlessRefundStatus.Unknown;

        Assert.Equal(
            GoCardlessBillingRequestStatus.ReadyToFulfil,
            GoCardlessStatusWords.Parse("ready_to_fulfil", unknownRequest));
        Assert.Equal(
            GoCardlessBillingRequestStatus.Fulfilled, GoCardlessStatusWords.Parse("fulfilled", unknownRequest));
        Assert.Equal(
            GoCardlessRefundStatus.PendingSubmission, GoCardlessStatusWords.Parse("pending_submission", unknownRefund));
        Assert.Equal(
            GoCardlessRefundStatus.FundsReturned, GoCardlessStatusWords.Parse("funds_returned", unknownRefund));
    }

    /// <summary>
    /// A word that is not exactly the snake case spelling of a member answers the unknown member: nothing numeric, no
    /// sign, no spaces, no other case, no list of words.
    /// </summary>
    /// <param name="raw">The word.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("5")]
    [InlineData(" 5")]
    [InlineData("+5")]
    [InlineData("-1")]
    [InlineData("99")]
    [InlineData("confirmed,paid_out")]
    [InlineData("confirmed, paid_out")]
    [InlineData(" confirmed")]
    [InlineData("confirmed ")]
    [InlineData("confirmed\n")]
    [InlineData("Confirmed")]
    [InlineData("PAID_OUT")]
    [InlineData("paidout")]
    [InlineData("paid out")]
    [InlineData("paid-out")]
    [InlineData("something_new")]
    [InlineData("unknown")]
    public void Parse_WordNotUnderstood_AnswersUnknown(string? raw)
    {
        Assert.Equal(
            GoCardlessPaymentStatus.Unknown, GoCardlessStatusWords.Parse(raw, GoCardlessPaymentStatus.Unknown));
    }

    /// <summary>
    /// A word of one enum is not read as a member of another: a billing request status is not a payment status.
    /// </summary>
    [Fact]
    public void Parse_WordOfAnotherEnum_AnswersUnknown()
    {
        Assert.Equal(
            GoCardlessPaymentStatus.Unknown, GoCardlessStatusWords.Parse("fulfilled", GoCardlessPaymentStatus.Unknown));
        Assert.Equal(
            GoCardlessBillingRequestStatus.Unknown,
            GoCardlessStatusWords.Parse("confirmed", GoCardlessBillingRequestStatus.Unknown));
    }
}
