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

    /// <summary>Creating a billing request that only sets up a mandate.</summary>
    public const string CreateMandateRequest = "create mandate request";

    /// <summary>Creating a customer.</summary>
    public const string CreateCustomer = "create customer";

    /// <summary>Reading a customer.</summary>
    public const string GetCustomer = "get customer";

    /// <summary>Recording the default mandate of a customer.</summary>
    public const string UpdateCustomer = "update customer";

    /// <summary>Reading a mandate.</summary>
    public const string GetMandate = "get mandate";

    /// <summary>Listing the mandates of a customer.</summary>
    public const string ListMandates = "list mandates";

    /// <summary>Listing the bank accounts of a customer.</summary>
    public const string ListBankAccounts = "list bank accounts";

    /// <summary>Cancelling a mandate.</summary>
    public const string CancelMandate = "cancel mandate";

    /// <summary>Taking a payment against a mandate.</summary>
    public const string CreateMandatePayment = "create mandate payment";

    /// <summary>Listing the payments of a customer.</summary>
    public const string ListPayments = "list payments";

    /// <summary>Listing the billing requests of a customer.</summary>
    public const string ListBillingRequests = "list billing requests";

    /// <summary>Cancelling a billing request.</summary>
    public const string CancelBillingRequest = "cancel billing request";

    /// <summary>Cancelling a payment.</summary>
    public const string CancelPayment = "cancel payment";

    /// <summary>Reading the creditors, to test the connection.</summary>
    public const string ListCreditors = "list creditors";
}
