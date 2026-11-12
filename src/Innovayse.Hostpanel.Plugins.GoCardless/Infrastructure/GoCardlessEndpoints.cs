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

    /// <summary>The path of the payments collection.</summary>
    private const string Payments = PathSeparator + GoCardlessMembers.Payments;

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
}
