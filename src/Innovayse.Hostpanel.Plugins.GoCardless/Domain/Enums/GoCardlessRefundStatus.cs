namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

/// <summary>
/// The status of a GoCardless refund as the Refunds API reports it. Read with
/// <see cref="GoCardlessStatusWords.Parse(string, GoCardlessRefundStatus)"/>. Values start at 1.
/// </summary>
internal enum GoCardlessRefundStatus
{
    /// <summary>A status this plugin does not know; treated as a refund that did not happen.</summary>
    Unknown = 1,

    /// <summary>The refund is created.</summary>
    Created = 2,

    /// <summary>The refund is created and not yet submitted to the banks; money will move back.</summary>
    PendingSubmission = 3,

    /// <summary>The refund is submitted to the banks; money will move back.</summary>
    Submitted = 4,

    /// <summary>The refund was paid out to the payer.</summary>
    Paid = 5,

    /// <summary>The refund was cancelled.</summary>
    Cancelled = 6,

    /// <summary>The refund bounced, so it did not reach the payer.</summary>
    Bounced = 7,

    /// <summary>The refund had its funds returned, so it did not reach the payer.</summary>
    FundsReturned = 8,
}
