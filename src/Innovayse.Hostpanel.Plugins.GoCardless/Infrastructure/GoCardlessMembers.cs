namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure;

/// <summary>
/// The names of the JSON members and query keys of the GoCardless API that this plugin writes or reads, each defined
/// once. Requests, answers and the query of the refund list all take their names from here.
/// </summary>
internal static class GoCardlessMembers
{
    /// <summary>The member that wraps a billing request, in a body and in an answer.</summary>
    public const string BillingRequests = "billing_requests";

    /// <summary>The member that wraps a billing request flow, in a body and in an answer.</summary>
    public const string BillingRequestFlows = "billing_request_flows";

    /// <summary>The member that wraps a payment in an answer.</summary>
    public const string Payments = "payments";

    /// <summary>The member that wraps a refund in a body and an answer, and holds the refunds of a list.</summary>
    public const string Refunds = "refunds";

    /// <summary>The member that wraps a customer in a body and in an answer.</summary>
    public const string Customers = "customers";

    /// <summary>The member that wraps a mandate in an answer, and holds the mandates of a list.</summary>
    public const string Mandates = "mandates";

    /// <summary>The member that holds the customer bank accounts of a list.</summary>
    public const string CustomerBankAccounts = "customer_bank_accounts";

    /// <summary>The collection of creditors, the cheapest authenticated read.</summary>
    public const string Creditors = "creditors";

    /// <summary>The link from a billing request to its customer, and the query key that filters by customer.</summary>
    public const string Customer = "customer";

    /// <summary>The link from a payment to the mandate it is taken against.</summary>
    public const string Mandate = "mandate";

    /// <summary>The part of a billing request that sets up a mandate.</summary>
    public const string MandateRequest = "mandate_request";

    /// <summary>The link from a billing request to the mandate created from its mandate request.</summary>
    public const string MandateRequestMandate = "mandate_request_mandate";

    /// <summary>The link from a mandate to the bank account it debits.</summary>
    public const string CustomerBankAccount = "customer_bank_account";

    /// <summary>The name of the bank of a bank account.</summary>
    public const string BankName = "bank_name";

    /// <summary>The last digits of the number of a bank account.</summary>
    public const string AccountNumberEnding = "account_number_ending";

    /// <summary>The e-mail address of a customer.</summary>
    public const string Email = "email";

    /// <summary>The first name of a customer.</summary>
    public const string GivenName = "given_name";

    /// <summary>The surname of a customer.</summary>
    public const string FamilyName = "family_name";

    /// <summary>The two-letter ISO 3166-1 country code of a customer.</summary>
    public const string CountryCode = "country_code";

    /// <summary>The phone number of a customer.</summary>
    public const string PhoneNumber = "phone_number";

    /// <summary>The language of the hosted page.</summary>
    public const string Language = "language";

    /// <summary>The customer details a hosted page is prefilled with.</summary>
    public const string PrefilledCustomer = "prefilled_customer";

    /// <summary>The metadata member that carries the host's client reference on a customer.</summary>
    public const string ClientReference = "clientReference";

    /// <summary>The metadata member that carries the id of the customer's default mandate.</summary>
    public const string DefaultMandate = "defaultMandate";

    /// <summary>The metadata member that carries the host's idempotency key on a stored charge.</summary>
    public const string ChargeKey = "chargeKey";

    /// <summary>The events a webhook delivery holds.</summary>
    public const string Events = "events";

    /// <summary>The kind of resource a webhook event is about.</summary>
    public const string ResourceType = "resource_type";

    /// <summary>What happened to the resource of a webhook event.</summary>
    public const string Action = "action";

    /// <summary>The identifier of a resource.</summary>
    public const string Id = "id";

    /// <summary>The status word of a resource.</summary>
    public const string Status = "status";

    /// <summary>The resources a resource links to.</summary>
    public const string Links = "links";

    /// <summary>The custom data of a resource.</summary>
    public const string Metadata = "metadata";

    /// <summary>An amount in minor units.</summary>
    public const string Amount = "amount";

    /// <summary>The total already refunded on a payment, in minor units.</summary>
    public const string AmountRefunded = "amount_refunded";

    /// <summary>The alphabetic currency code.</summary>
    public const string Currency = "currency";

    /// <summary>The human readable description of a payment request.</summary>
    public const string Description = "description";

    /// <summary>The payment request of a billing request.</summary>
    public const string PaymentRequest = "payment_request";

    /// <summary>Whether a payer may fall back from an instant bank payment to a bank debit.</summary>
    public const string FallbackEnabled = "fallback_enabled";

    /// <summary>The link from a billing request to the payment created from its payment request.</summary>
    public const string PaymentRequestPayment = "payment_request_payment";

    /// <summary>The link from a flow to its billing request.</summary>
    public const string BillingRequest = "billing_request";

    /// <summary>The address the payer is sent back to when a flow ends.</summary>
    public const string RedirectUri = "redirect_uri";

    /// <summary>The address the payer is sent to when there is no way forward in a flow.</summary>
    public const string ExitUri = "exit_uri";

    /// <summary>The hosted page address of a flow.</summary>
    public const string AuthorisationUrl = "authorisation_url";

    /// <summary>The link from a refund to its payment, and the query key that filters refunds by payment.</summary>
    public const string Payment = "payment";

    /// <summary>What a payment will have refunded in total once a refund is made.</summary>
    public const string TotalAmountConfirmation = "total_amount_confirmation";

    /// <summary>The metadata member that carries the host's order number on a billing request.</summary>
    public const string OrderNumber = "orderNumber";

    /// <summary>The metadata member that carries the host's refund id on a refund.</summary>
    public const string RefundId = "refundId";

    /// <summary>The paging information of a list answer.</summary>
    public const string Meta = "meta";

    /// <summary>The cursors of a list answer.</summary>
    public const string Cursors = "cursors";

    /// <summary>The cursor of the next page of a list, and the query key that asks for it.</summary>
    public const string After = "after";

    /// <summary>The query key that sets the size of a page.</summary>
    public const string Limit = "limit";

    /// <summary>The member that wraps the error of a failed call.</summary>
    public const string Error = "error";

    /// <summary>The error type code.</summary>
    public const string Type = "type";

    /// <summary>The individual errors of a failed call.</summary>
    public const string Errors = "errors";

    /// <summary>The error reason code.</summary>
    public const string Reason = "reason";

    /// <summary>The link in an error that names the resource an idempotency conflict is about.</summary>
    public const string ConflictingResourceId = "conflicting_resource_id";
}
