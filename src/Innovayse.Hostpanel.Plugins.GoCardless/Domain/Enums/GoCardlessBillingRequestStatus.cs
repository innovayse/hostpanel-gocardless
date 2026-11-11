namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

/// <summary>
/// The status of a GoCardless billing request, the object the hosted page works on and that creates the payment once
/// the payer has finished. Read with
/// <see cref="GoCardlessStatusWords.Parse(string, GoCardlessBillingRequestStatus)"/>. Values start at 1.
/// </summary>
internal enum GoCardlessBillingRequestStatus
{
    /// <summary>A status this plugin does not know; treated as not finished.</summary>
    Unknown = 1,

    /// <summary>The billing request waits for the payer.</summary>
    Pending = 2,

    /// <summary>The payer has done everything and the billing request can be fulfilled.</summary>
    ReadyToFulfil = 3,

    /// <summary>The billing request is being fulfilled.</summary>
    Fulfilling = 4,

    /// <summary>The billing request is fulfilled and the payment exists.</summary>
    Fulfilled = 5,

    /// <summary>The billing request was cancelled and cannot be used.</summary>
    Cancelled = 6,
}
