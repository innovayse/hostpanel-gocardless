using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure;

/// <summary>The GoCardless API hosts and endpoints this plugin calls.</summary>
internal static class GoCardlessEndpoints
{
    /// <summary>The separator that starts every path; the collection names come from the members they share.</summary>
    private const string PathSeparator = "/";

    /// <summary>The path of the billing requests collection: create a billing request.</summary>
    public const string BillingRequests = PathSeparator + GoCardlessMembers.BillingRequests;

    /// <summary>
    /// The path of the billing request flows collection: create the hosted page flow of a billing request.
    /// </summary>
    public const string BillingRequestFlows = PathSeparator + GoCardlessMembers.BillingRequestFlows;

    /// <summary>The path of the refunds collection: create a refund and list the refunds of a payment.</summary>
    public const string Refunds = PathSeparator + GoCardlessMembers.Refunds;

    /// <summary>The path of the payments collection: take a payment against a mandate.</summary>
    public const string Payments = PathSeparator + GoCardlessMembers.Payments;

    /// <summary>The path of the customers collection: create a customer.</summary>
    public const string Customers = PathSeparator + GoCardlessMembers.Customers;

    /// <summary>The path of the creditors collection, read with a limit of one to test the connection.</summary>
    public const string CreditorProbe = PathSeparator + GoCardlessMembers.Creditors + "?limit=1";

    /// <summary>The path segment that starts an action on a resource.</summary>
    private const string CancelAction = "/actions/cancel";

    /// <summary>The path of the mandates collection.</summary>
    private const string Mandates = PathSeparator + GoCardlessMembers.Mandates;

    /// <summary>The path of the customer bank accounts collection.</summary>
    private const string BankAccounts = PathSeparator + GoCardlessMembers.CustomerBankAccounts;

    /// <summary>The most mandates, bank accounts or payments one list call asks for, which is the most GoCardless returns.</summary>
    private const int ListLimit = 500;

    /// <summary>The API host of the live environment.</summary>
    private const string LiveBaseAddress = "https://api.gocardless.com";

    /// <summary>The API host of the sandbox.</summary>
    private const string SandboxBaseAddress = "https://api-sandbox.gocardless.com";

    /// <summary>The most refunds one list call asks for, which is the most GoCardless returns.</summary>
    private const int RefundListLimit = 500;

    /// <summary>Gets the API host of an environment. The two hosts never serve each other's tokens.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The base address, without a trailing slash.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string BaseAddress(GoCardlessMode mode)
    {
        return mode switch
        {
            GoCardlessMode.Sandbox => SandboxBaseAddress,
            GoCardlessMode.Live => LiveBaseAddress,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown GoCardless mode."),
        };
    }

    /// <summary>Gets the path of one billing request.</summary>
    /// <param name="billingRequestId">The billing request id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string BillingRequest(string billingRequestId)
    {
        return $"{BillingRequests}/{Uri.EscapeDataString(billingRequestId)}";
    }

    /// <summary>Gets the path of one payment.</summary>
    /// <param name="paymentId">The payment id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Payment(string paymentId)
    {
        return $"{Payments}/{Uri.EscapeDataString(paymentId)}";
    }

    /// <summary>Gets the path of one refund.</summary>
    /// <param name="refundId">The refund id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Refund(string refundId)
    {
        return $"{Refunds}/{Uri.EscapeDataString(refundId)}";
    }

    /// <summary>Gets the path and query that list the refunds of one payment.</summary>
    /// <param name="paymentId">The payment id; escaped so it can never change the query.</param>
    /// <returns>The path with the payment filter and the page size.</returns>
    public static string RefundList(string paymentId)
    {
        var payment = $"{GoCardlessMembers.Payment}={Uri.EscapeDataString(paymentId)}";
        return $"{Refunds}?{payment}&{GoCardlessMembers.Limit}={RefundListLimit}";
    }

    /// <summary>Gets the path of one customer.</summary>
    /// <param name="customerId">The customer id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Customer(string customerId)
    {
        return $"{Customers}/{Uri.EscapeDataString(customerId)}";
    }

    /// <summary>Gets the path of one mandate.</summary>
    /// <param name="mandateId">The mandate id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Mandate(string mandateId)
    {
        return $"{Mandates}/{Uri.EscapeDataString(mandateId)}";
    }

    /// <summary>Gets the path of the action that cancels a mandate.</summary>
    /// <param name="mandateId">The mandate id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string MandateCancel(string mandateId)
    {
        return Mandate(mandateId) + CancelAction;
    }

    /// <summary>Gets the path of the action that cancels a payment.</summary>
    /// <param name="paymentId">The payment id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string PaymentCancel(string paymentId)
    {
        return Payment(paymentId) + CancelAction;
    }

    /// <summary>Gets the path of the action that cancels a billing request.</summary>
    /// <param name="billingRequestId">The billing request id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string BillingRequestCancel(string billingRequestId)
    {
        return BillingRequest(billingRequestId) + CancelAction;
    }

    /// <summary>Gets the path and query that list the mandates of one customer.</summary>
    /// <param name="customerId">The customer id; escaped so it can never change the query.</param>
    /// <returns>The path with the customer filter and the page size.</returns>
    public static string MandateList(string customerId)
    {
        return $"{Mandates}?{CustomerFilter(customerId)}&{GoCardlessMembers.Limit}={ListLimit}";
    }

    /// <summary>Gets the path and query that list the bank accounts of one customer.</summary>
    /// <param name="customerId">The customer id; escaped so it can never change the query.</param>
    /// <returns>The path with the customer filter and the page size.</returns>
    public static string BankAccountList(string customerId)
    {
        return $"{BankAccounts}?{CustomerFilter(customerId)}&{GoCardlessMembers.Limit}={ListLimit}";
    }

    /// <summary>Gets the path and query that list one page of the payments of one customer.</summary>
    /// <param name="customerId">The customer id; escaped so it can never change the query.</param>
    /// <param name="after">The cursor of the page, or <see langword="null"/> for the first page; escaped.</param>
    /// <returns>The path with the customer filter, the page size and the cursor.</returns>
    public static string PaymentList(string customerId, string? after)
    {
        var path = $"{Payments}?{CustomerFilter(customerId)}&{GoCardlessMembers.Limit}={ListLimit}";
        return after is null ? path : $"{path}&{GoCardlessMembers.After}={Uri.EscapeDataString(after)}";
    }

    /// <summary>Gets the path and query that list one page of the billing requests of one customer.</summary>
    /// <param name="customerId">The customer id; escaped so it can never change the query.</param>
    /// <param name="after">The cursor of the page, or <see langword="null"/> for the first page; escaped.</param>
    /// <returns>The path with the customer filter, the page size and the cursor.</returns>
    public static string BillingRequestList(string customerId, string? after)
    {
        var path = $"{BillingRequests}?{CustomerFilter(customerId)}&{GoCardlessMembers.Limit}={ListLimit}";
        return after is null ? path : $"{path}&{GoCardlessMembers.After}={Uri.EscapeDataString(after)}";
    }

    /// <summary>Builds the query part that filters a list by customer.</summary>
    /// <param name="customerId">The customer id; escaped.</param>
    /// <returns>The query part.</returns>
    private static string CustomerFilter(string customerId)
    {
        return $"{GoCardlessMembers.Customer}={Uri.EscapeDataString(customerId)}";
    }
}
