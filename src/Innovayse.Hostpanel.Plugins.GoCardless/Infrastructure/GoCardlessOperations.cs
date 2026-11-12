namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure;

/// <summary>
/// The names of the operations this plugin performs at GoCardless, as they appear in a failure message.
/// </summary>
internal static class GoCardlessOperations
{
    /// <summary>Creating a billing request.</summary>
    public const string CreateBillingRequest = "create billing request";

    /// <summary>Creating the hosted page flow of a billing request.</summary>
    public const string CreateFlow = "create billing request flow";

    /// <summary>Reading a billing request.</summary>
    public const string GetBillingRequest = "get billing request";

    /// <summary>Reading a payment.</summary>
    public const string GetPayment = "get payment";

    /// <summary>Creating a refund.</summary>
    public const string CreateRefund = "create refund";

    /// <summary>Reading a refund.</summary>
    public const string GetRefund = "get refund";

    /// <summary>Listing the refunds of a payment.</summary>
    public const string ListRefunds = "list refunds";
}
