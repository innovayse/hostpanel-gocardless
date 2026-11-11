namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

/// <summary>
/// Why the plugin itself refused to go on with an answer GoCardless gave, though the call succeeded. Values start at 1
/// and a number is never reused for another reason.
/// </summary>
internal enum GoCardlessRejection
{
    /// <summary>GoCardless named a payer address that is not a hosted page of the configured environment.</summary>
    ForeignHostedPage = 1,

    /// <summary>GoCardless created a refund that is not on its way to the payer, or created none.</summary>
    RefundNotDone = 2,
}
