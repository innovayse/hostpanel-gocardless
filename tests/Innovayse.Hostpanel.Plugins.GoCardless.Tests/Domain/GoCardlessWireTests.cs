using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Domain;

/// <summary>Reading GoCardless's status words: a word never read as something it is not.</summary>
public sealed class GoCardlessWireTests
{
    /// <summary>Every payment status word reads into its own member, underscores and case ignored.</summary>
    [Fact]
    public void Parse_ReadsEveryPaymentStatus()
    {
        Assert.Equal(GoCardlessPaymentStatus.PendingCustomerApproval, GoCardlessWire.Parse("pending_customer_approval", GoCardlessPaymentStatus.Unknown));
        Assert.Equal(GoCardlessPaymentStatus.PendingSubmission, GoCardlessWire.Parse("pending_submission", GoCardlessPaymentStatus.Unknown));
        Assert.Equal(GoCardlessPaymentStatus.Submitted, GoCardlessWire.Parse("submitted", GoCardlessPaymentStatus.Unknown));
        Assert.Equal(GoCardlessPaymentStatus.Confirmed, GoCardlessWire.Parse("confirmed", GoCardlessPaymentStatus.Unknown));
        Assert.Equal(GoCardlessPaymentStatus.PaidOut, GoCardlessWire.Parse("paid_out", GoCardlessPaymentStatus.Unknown));
        Assert.Equal(GoCardlessPaymentStatus.PaidOut, GoCardlessWire.Parse("PAID_OUT", GoCardlessPaymentStatus.Unknown));
        Assert.Equal(GoCardlessPaymentStatus.Cancelled, GoCardlessWire.Parse("cancelled", GoCardlessPaymentStatus.Unknown));
        Assert.Equal(GoCardlessPaymentStatus.CustomerApprovalDenied, GoCardlessWire.Parse("customer_approval_denied", GoCardlessPaymentStatus.Unknown));
        Assert.Equal(GoCardlessPaymentStatus.Failed, GoCardlessWire.Parse("failed", GoCardlessPaymentStatus.Unknown));
        Assert.Equal(GoCardlessPaymentStatus.ChargedBack, GoCardlessWire.Parse("charged_back", GoCardlessPaymentStatus.Unknown));
    }

    /// <summary>Billing request and refund status words read into their own members too.</summary>
    [Fact]
    public void Parse_ReadsBillingRequestAndRefundStatuses()
    {
        Assert.Equal(GoCardlessBillingRequestStatus.ReadyToFulfil, GoCardlessWire.Parse("ready_to_fulfil", GoCardlessBillingRequestStatus.Unknown));
        Assert.Equal(GoCardlessBillingRequestStatus.Fulfilled, GoCardlessWire.Parse("fulfilled", GoCardlessBillingRequestStatus.Unknown));
        Assert.Equal(GoCardlessRefundStatus.PendingSubmission, GoCardlessWire.Parse("pending_submission", GoCardlessRefundStatus.Unknown));
        Assert.Equal(GoCardlessRefundStatus.FundsReturned, GoCardlessWire.Parse("funds_returned", GoCardlessRefundStatus.Unknown));
    }

    /// <summary>A word that is missing, empty, numeric, undefined or not a member of the enum answers the unknown member.</summary>
    /// <param name="raw">The word.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("5")]
    [InlineData("99")]
    [InlineData("something_new")]
    [InlineData("paid out")]
    public void Parse_AnswersUnknownForAWordThatIsNotUnderstood(string? raw)
    {
        Assert.Equal(GoCardlessPaymentStatus.Unknown, GoCardlessWire.Parse(raw, GoCardlessPaymentStatus.Unknown));
    }

    /// <summary>A word of one enum is not read as a member of another: a billing request status is not a payment status.</summary>
    [Fact]
    public void Parse_DoesNotReadAWordOfAnotherEnum()
    {
        Assert.Equal(GoCardlessPaymentStatus.Unknown, GoCardlessWire.Parse("fulfilled", GoCardlessPaymentStatus.Unknown));
        Assert.Equal(GoCardlessBillingRequestStatus.Unknown, GoCardlessWire.Parse("confirmed", GoCardlessBillingRequestStatus.Unknown));
    }
}
