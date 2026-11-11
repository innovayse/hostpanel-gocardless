using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Domain;

/// <summary>Reading GoCardless's status words: a word is never read as something it is not.</summary>
public sealed class GoCardlessStatusWordsTests
{
    /// <summary>The wire word of every payment status member, so a renamed member cannot change it.</summary>
    private static readonly IReadOnlyDictionary<GoCardlessPaymentStatus, string> PaymentWords =
        new Dictionary<GoCardlessPaymentStatus, string>
        {
            [GoCardlessPaymentStatus.PendingCustomerApproval] = "pending_customer_approval",
            [GoCardlessPaymentStatus.PendingSubmission] = "pending_submission",
            [GoCardlessPaymentStatus.Submitted] = "submitted",
            [GoCardlessPaymentStatus.Confirmed] = "confirmed",
            [GoCardlessPaymentStatus.PaidOut] = "paid_out",
            [GoCardlessPaymentStatus.Cancelled] = "cancelled",
            [GoCardlessPaymentStatus.CustomerApprovalDenied] = "customer_approval_denied",
            [GoCardlessPaymentStatus.Failed] = "failed",
            [GoCardlessPaymentStatus.ChargedBack] = "charged_back",
        };

    /// <summary>The wire word of every billing request status member, written out the same way.</summary>
    private static readonly IReadOnlyDictionary<GoCardlessBillingRequestStatus, string> BillingRequestWords =
        new Dictionary<GoCardlessBillingRequestStatus, string>
        {
            [GoCardlessBillingRequestStatus.Pending] = "pending",
            [GoCardlessBillingRequestStatus.ReadyToFulfil] = "ready_to_fulfil",
            [GoCardlessBillingRequestStatus.Fulfilling] = "fulfilling",
            [GoCardlessBillingRequestStatus.Fulfilled] = "fulfilled",
            [GoCardlessBillingRequestStatus.Cancelled] = "cancelled",
        };

    /// <summary>The wire word of every refund status member, written out the same way.</summary>
    private static readonly IReadOnlyDictionary<GoCardlessRefundStatus, string> RefundWords =
        new Dictionary<GoCardlessRefundStatus, string>
        {
            [GoCardlessRefundStatus.Created] = "created",
            [GoCardlessRefundStatus.PendingSubmission] = "pending_submission",
            [GoCardlessRefundStatus.Submitted] = "submitted",
            [GoCardlessRefundStatus.Paid] = "paid",
            [GoCardlessRefundStatus.Cancelled] = "cancelled",
            [GoCardlessRefundStatus.Bounced] = "bounced",
            [GoCardlessRefundStatus.FundsReturned] = "funds_returned",
        };

    /// <summary>Gets one row for every payment status member: its name and its pinned word.</summary>
    /// <returns>The rows.</returns>
    public static IEnumerable<object[]> PaymentRows()
    {
        return Rows(PaymentWords);
    }

    /// <summary>Gets one row for every billing request status member: its name and its pinned word.</summary>
    /// <returns>The rows.</returns>
    public static IEnumerable<object[]> BillingRequestRows()
    {
        return Rows(BillingRequestWords);
    }

    /// <summary>Gets one row for every refund status member: its name and its pinned word.</summary>
    /// <returns>The rows.</returns>
    public static IEnumerable<object[]> RefundRows()
    {
        return Rows(RefundWords);
    }

    /// <summary>Every payment status member reads from its pinned word.</summary>
    /// <param name="member">The member name.</param>
    /// <param name="word">The word GoCardless sends for it.</param>
    [Theory]
    [MemberData(nameof(PaymentRows))]
    public void Parse_PaymentStatusWord_ReadsItsMember(string member, string word)
    {
        AssertReads(GoCardlessPaymentStatus.Unknown, member, word);
    }

    /// <summary>Every billing request status member reads from its pinned word.</summary>
    /// <param name="member">The member name.</param>
    /// <param name="word">The word GoCardless sends for it.</param>
    [Theory]
    [MemberData(nameof(BillingRequestRows))]
    public void Parse_BillingRequestStatusWord_ReadsItsMember(string member, string word)
    {
        AssertReads(GoCardlessBillingRequestStatus.Unknown, member, word);
    }

    /// <summary>Every refund status member reads from its pinned word.</summary>
    /// <param name="member">The member name.</param>
    /// <param name="word">The word GoCardless sends for it.</param>
    [Theory]
    [MemberData(nameof(RefundRows))]
    public void Parse_RefundStatusWord_ReadsItsMember(string member, string word)
    {
        AssertReads(GoCardlessRefundStatus.Unknown, member, word);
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

    /// <summary>
    /// Builds a row for every member of an enum except <c>Unknown</c>, so a member added without a pinned word fails
    /// the test run instead of going unchecked.
    /// </summary>
    /// <typeparam name="TEnum">The status enum.</typeparam>
    /// <param name="words">The pinned word of each member.</param>
    /// <returns>The rows of member name and word.</returns>
    private static IEnumerable<object[]> Rows<TEnum>(IReadOnlyDictionary<TEnum, string> words)
        where TEnum : struct, Enum
    {
        return Enum.GetValues<TEnum>()
            .Where(member => member.ToString() != "Unknown")
            .Select(member => new object[] { member.ToString(), words[member] });
    }

    /// <summary>Asserts that a word reads into the named member of an enum.</summary>
    /// <typeparam name="TEnum">The status enum.</typeparam>
    /// <param name="unknown">The member to answer for a word that is not understood.</param>
    /// <param name="member">The name of the member the word stands for.</param>
    /// <param name="word">The word GoCardless sends.</param>
    private static void AssertReads<TEnum>(TEnum unknown, string member, string word)
        where TEnum : struct, Enum
    {
        Assert.Equal(Enum.Parse<TEnum>(member), GoCardlessStatusWords.Parse(word, unknown));
    }
}
