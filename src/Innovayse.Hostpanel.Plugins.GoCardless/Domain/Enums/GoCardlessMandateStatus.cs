namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

/// <summary>
/// The status of a GoCardless mandate as the Mandates API reports it. Read with
/// <see cref="GoCardlessStatusWords.Parse(string, GoCardlessMandateStatus)"/>, which reads the snake case wire words.
/// Values start at 1.
/// </summary>
internal enum GoCardlessMandateStatus
{
    /// <summary>A status this plugin does not know; a mandate in it is never charged.</summary>
    Unknown = 1,

    /// <summary>The payer has not yet approved the mandate.</summary>
    PendingCustomerApproval = 2,

    /// <summary>The mandate is created and not yet submitted to the bank; payments can already be taken against it.</summary>
    PendingSubmission = 3,

    /// <summary>The mandate is submitted to the bank; payments can already be taken against it.</summary>
    Submitted = 4,

    /// <summary>The mandate is active.</summary>
    Active = 5,

    /// <summary>The payer suspended the mandate.</summary>
    SuspendedByPayer = 6,

    /// <summary>The bank refused to set the mandate up.</summary>
    Failed = 7,

    /// <summary>The mandate was cancelled.</summary>
    Cancelled = 8,

    /// <summary>The mandate went unused for too long and expired.</summary>
    Expired = 9,

    /// <summary>A one-off mandate that has been used.</summary>
    Consumed = 10,

    /// <summary>The mandate is blocked.</summary>
    Blocked = 11,
}
