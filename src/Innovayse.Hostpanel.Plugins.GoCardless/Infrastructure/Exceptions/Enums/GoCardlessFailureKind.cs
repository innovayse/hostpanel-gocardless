namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions.Enums;

/// <summary>
/// Why a call to GoCardless failed, so a caller and a test can tell the failures apart without reading a message.
/// Values start at 1 and a number is never reused for another kind.
/// </summary>
internal enum GoCardlessFailureKind
{
    /// <summary>GoCardless answered with a failure status and an error of its own.</summary>
    VendorError = 1,

    /// <summary>GoCardless answered with a success status, but the body is not the JSON the call promises.</summary>
    UnreadableBody = 2,

    /// <summary>GoCardless did not answer in time.</summary>
    Timeout = 3,

    /// <summary>GoCardless could not be reached.</summary>
    Transport = 4,

    /// <summary>GoCardless named a payer address that is not a hosted page of the configured environment.</summary>
    ForeignHost = 5,

    /// <summary>GoCardless created a refund that is not on its way to the payer, or created none.</summary>
    RefundNotDone = 6,
}
