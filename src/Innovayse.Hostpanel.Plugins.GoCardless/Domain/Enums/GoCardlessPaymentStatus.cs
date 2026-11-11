namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

/// <summary>
/// The status of a GoCardless payment as the Payments API reports it. Read with
/// <see cref="GoCardlessStatusWords.Parse(string, GoCardlessPaymentStatus)"/>, which reads the snake case wire words
/// (<c>paid_out</c> reads as <see cref="PaidOut"/>). Values start at 1.
/// </summary>
internal enum GoCardlessPaymentStatus
{
    /// <summary>A status this plugin does not know; treated as not finished.</summary>
    Unknown = 1,

    /// <summary>GoCardless waits for the payer to approve the payment.</summary>
    PendingCustomerApproval = 2,

    /// <summary>The payment is created and not yet submitted to the banks.</summary>
    PendingSubmission = 3,

    /// <summary>The payment is submitted to the banks and can still fail.</summary>
    Submitted = 4,

    /// <summary>GoCardless has confirmed the payment as collected. The plugin reports this as paid.</summary>
    Confirmed = 5,

    /// <summary>The payment is included in a payout to the merchant. The plugin reports this as paid.</summary>
    PaidOut = 6,

    /// <summary>The payment was cancelled.</summary>
    Cancelled = 7,

    /// <summary>The payer denied the approval of the payment.</summary>
    CustomerApprovalDenied = 8,

    /// <summary>The payment failed; a payment can also fail after it was confirmed when a bank reports late.</summary>
    Failed = 9,

    /// <summary>The payment was charged back, so the money is no longer the merchant's.</summary>
    ChargedBack = 10,
}
