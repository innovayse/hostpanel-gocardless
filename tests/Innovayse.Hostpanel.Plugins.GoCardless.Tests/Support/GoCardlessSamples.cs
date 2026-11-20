namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

/// <summary>
/// Synthetic GoCardless answers shaped like the API writes them. Nothing in them is a real id, token or payer.
/// </summary>
internal static class GoCardlessSamples
{
    /// <summary>The billing request id every sample uses; it is the gateway order id of the plugin.</summary>
    public const string BillingRequestId = "BRQ0000SYNTHETIC1";

    /// <summary>The payment id every sample uses.</summary>
    public const string PaymentId = "PM0000SYNTHETIC1";

    /// <summary>The refund id every sample refund uses.</summary>
    public const string RefundId = "RF0000SYNTHETIC1";

    /// <summary>The customer id every sample uses.</summary>
    public const string CustomerId = "CU0000SYNTHETIC1";

    /// <summary>The mandate id every sample uses.</summary>
    public const string MandateId = "MD0000SYNTHETIC1";

    /// <summary>The bank account id every sample uses.</summary>
    public const string BankAccountId = "BA0000SYNTHETIC1";

    /// <summary>The path that creates a customer.</summary>
    public const string CustomersPath = "/customers";

    /// <summary>The path of the sample customer.</summary>
    public const string CustomerPath = CustomersPath + "/" + CustomerId;

    /// <summary>The path that lists mandates.</summary>
    public const string MandatesPath = "/mandates";

    /// <summary>The path of the sample mandate.</summary>
    public const string MandatePath = MandatesPath + "/" + MandateId;

    /// <summary>The path of the action that cancels the sample mandate.</summary>
    public const string MandateCancelPath = MandatePath + "/actions/cancel";

    /// <summary>The path that lists bank accounts.</summary>
    public const string BankAccountsPath = "/customer_bank_accounts";

    /// <summary>The path that creates and lists payments.</summary>
    public const string PaymentsPath = "/payments";

    /// <summary>The path of the action that cancels the sample payment.</summary>
    public const string PaymentCancelPath = PaymentPath + "/actions/cancel";

    /// <summary>The path of the action that cancels the sample billing request.</summary>
    public const string BillingRequestCancelPath = BillingRequestsPath + "/" + BillingRequestId + "/actions/cancel";

    /// <summary>The path the connection test reads.</summary>
    public const string CreditorsPath = "/creditors";

    /// <summary>The idempotency key of the host that every sample stored charge carries.</summary>
    public const string ChargeKey = "host-charge-key-1";

    /// <summary>The path that creates a billing request.</summary>
    public const string BillingRequestsPath = "/billing_requests";

    /// <summary>The path of the sample billing request.</summary>
    public const string BillingRequestPath = BillingRequestsPath + "/" + BillingRequestId;

    /// <summary>The path that creates a billing request flow.</summary>
    public const string FlowsPath = "/billing_request_flows";

    /// <summary>The path of the sample payment.</summary>
    public const string PaymentPath = "/payments/" + PaymentId;

    /// <summary>The path that creates a refund and lists them.</summary>
    public const string RefundsPath = "/refunds";

    /// <summary>The path of the sample refund.</summary>
    public const string RefundPath = RefundsPath + "/" + RefundId;

    /// <summary>The hosted page the sandbox sample flow sends the payer to.</summary>
    public const string SandboxHostedPage =
        "https://pay-sandbox.gocardless.com/billing/static/flow?id=BRF0000SYNTHETIC1";

    /// <summary>The hosted page the live sample flow sends the payer to.</summary>
    public const string LiveHostedPage = "https://pay.gocardless.com/billing/static/flow?id=BRF0000SYNTHETIC1";

    /// <summary>The free text GoCardless puts in the <c>message</c> of an error; no failure may repeat it.</summary>
    public const string Message = "SECRET-MESSAGE-TEXT";

    /// <summary>The answer GoCardless gives for a resource that does not exist.</summary>
    public static readonly string ResourceNotFoundError = Error("invalid_api_usage", "resource_not_found");

    /// <summary>Builds a billing request answer.</summary>
    /// <param name="status">The billing request status word.</param>
    /// <param name="paymentId">
    /// The id of the payment the billing request created, or <see langword="null"/> for none.
    /// </param>
    /// <param name="id">The billing request id the answer carries.</param>
    /// <param name="mandateId">The id of the mandate the billing request created, or <see langword="null"/> for none.</param>
    /// <returns>The JSON.</returns>
    public static string BillingRequest(
        string status, string? paymentId = PaymentId, string id = BillingRequestId, string? mandateId = null)
    {
        var parts = new List<string>();
        if (paymentId is not null)
        {
            parts.Add("\"payment_request_payment\":\"" + paymentId + "\"");
        }

        if (mandateId is not null)
        {
            parts.Add("\"mandate_request_mandate\":\"" + mandateId + "\"");
        }

        var links = "{" + string.Join(",", parts) + "}";
        return "{\"billing_requests\":{\"id\":\"" + id + "\",\"status\":\"" + status + "\",\"links\":" + links + "}}";
    }

    /// <summary>Builds a customer answer.</summary>
    /// <param name="defaultMandateId">The default mandate kept in the metadata, or <see langword="null"/> for none.</param>
    /// <param name="id">The customer id.</param>
    /// <returns>The JSON.</returns>
    public static string Customer(string? defaultMandateId = null, string id = CustomerId)
    {
        var metadata = defaultMandateId is null ? "{}" : "{\"defaultMandate\":\"" + defaultMandateId + "\"}";
        return "{\"customers\":{\"id\":\"" + id + "\",\"metadata\":" + metadata + "}}";
    }

    /// <summary>Builds the mandate object, without the wrapper a single answer puts around it.</summary>
    /// <param name="status">The mandate status word.</param>
    /// <param name="customerId">The customer the mandate names.</param>
    /// <param name="id">The mandate id.</param>
    /// <param name="bankAccountId">The bank account the mandate names.</param>
    /// <returns>The JSON object.</returns>
    public static string MandateObject(
        string status = "active",
        string customerId = CustomerId,
        string id = MandateId,
        string bankAccountId = BankAccountId)
    {
        return "{\"id\":\"" + id + "\",\"status\":\"" + status + "\",\"links\":{\"customer\":\"" + customerId
            + "\",\"customer_bank_account\":\"" + bankAccountId + "\"}}";
    }

    /// <summary>Builds a mandate answer.</summary>
    /// <param name="status">The mandate status word.</param>
    /// <param name="customerId">The customer the mandate names.</param>
    /// <param name="id">The mandate id.</param>
    /// <returns>The JSON.</returns>
    public static string Mandate(string status = "active", string customerId = CustomerId, string id = MandateId)
    {
        return "{\"mandates\":" + MandateObject(status, customerId, id) + "}";
    }

    /// <summary>Builds the answer of the mandate list.</summary>
    /// <param name="mandates">The mandate objects to list, already written as JSON.</param>
    /// <returns>The JSON.</returns>
    public static string MandateList(params string[] mandates)
    {
        return "{\"mandates\":[" + string.Join(",", mandates) + "],\"meta\":{\"cursors\":{\"before\":null,\"after\":null}}}";
    }

    /// <summary>Builds the answer of the bank account list with the sample account.</summary>
    /// <returns>The JSON.</returns>
    public static string BankAccountList()
    {
        return "{\"customer_bank_accounts\":[{\"id\":\"" + BankAccountId
            + "\",\"bank_name\":\"Synthetic Bank\",\"account_number_ending\":\"11\"}]}";
    }

    /// <summary>Builds the payment object, without the wrapper a single answer puts around it.</summary>
    /// <param name="status">The payment status word.</param>
    /// <param name="chargeKey">The host's charge key kept in the metadata, or <see langword="null"/> for none.</param>
    /// <param name="id">The payment id.</param>
    /// <returns>The JSON object.</returns>
    public static string PaymentObject(string status, string? chargeKey = ChargeKey, string id = PaymentId)
    {
        var metadata = chargeKey is null ? "{}" : "{\"chargeKey\":\"" + chargeKey + "\"}";
        return "{\"id\":\"" + id + "\",\"status\":\"" + status + "\",\"amount\":1050,\"amount_refunded\":0,"
            + "\"currency\":\"EUR\",\"metadata\":" + metadata + "}";
    }

    /// <summary>Builds the answer that creates a payment against a mandate.</summary>
    /// <param name="status">The payment status word.</param>
    /// <returns>The JSON.</returns>
    public static string MandatePayment(string status)
    {
        return "{\"payments\":" + PaymentObject(status) + "}";
    }

    /// <summary>Builds one page of the payment list.</summary>
    /// <param name="after">The cursor of the next page as JSON: <c>null</c> or a quoted text.</param>
    /// <param name="payments">The payment objects to list, already written as JSON.</param>
    /// <returns>The JSON.</returns>
    public static string PaymentList(string after, params string[] payments)
    {
        return "{\"payments\":[" + string.Join(",", payments) + "],\"meta\":{\"cursors\":{\"before\":null,\"after\":"
            + after + "},\"limit\":500}}";
    }

    /// <summary>Builds a billing request flow answer.</summary>
    /// <param name="authorisationUrl">The hosted page address, or <see langword="null"/> to leave it out.</param>
    /// <returns>The JSON.</returns>
    public static string Flow(string? authorisationUrl = SandboxHostedPage)
    {
        var url = authorisationUrl is null ? string.Empty : ",\"authorisation_url\":\"" + authorisationUrl + "\"";
        return "{\"billing_request_flows\":{\"id\":\"BRF0000SYNTHETIC1\"" + url + "}}";
    }

    /// <summary>Builds a payment answer.</summary>
    /// <param name="status">The payment status word.</param>
    /// <param name="amount">The amount as a JSON number, or <see langword="null"/> to leave the amount out.</param>
    /// <param name="currency">The alphabetic currency code, or <see langword="null"/> to leave it out.</param>
    /// <param name="amountRefunded">
    /// The refunded total as a JSON number, or <see langword="null"/> to leave it out.
    /// </param>
    /// <param name="id">The payment id the answer carries.</param>
    /// <returns>The JSON.</returns>
    public static string Payment(
        string status,
        string? amount = "1050",
        string? currency = "EUR",
        string? amountRefunded = "0",
        string id = PaymentId)
    {
        var parts = new List<string> { "\"id\":\"" + id + "\"", "\"status\":\"" + status + "\"" };
        if (amount is not null)
        {
            parts.Add("\"amount\":" + amount);
        }

        if (amountRefunded is not null)
        {
            parts.Add("\"amount_refunded\":" + amountRefunded);
        }

        if (currency is not null)
        {
            parts.Add("\"currency\":\"" + currency + "\"");
        }

        return "{\"payments\":{" + string.Join(",", parts) + "}}";
    }

    /// <summary>Builds the refund object, without the wrapper a single answer puts around it.</summary>
    /// <param name="status">The refund status word.</param>
    /// <param name="hostRefundId">The host refund id kept in the metadata, or <see langword="null"/> for none.</param>
    /// <param name="id">The refund id.</param>
    /// <returns>The JSON object.</returns>
    public static string RefundObject(string status = "created", string? hostRefundId = null, string id = RefundId)
    {
        var metadata = hostRefundId is null ? "{}" : "{\"refundId\":\"" + hostRefundId + "\"}";
        return "{\"id\":\"" + id + "\",\"status\":\"" + status + "\",\"metadata\":" + metadata + "}";
    }

    /// <summary>Builds a refund answer.</summary>
    /// <param name="status">The refund status word.</param>
    /// <param name="hostRefundId">The host refund id kept in the metadata, or <see langword="null"/> for none.</param>
    /// <param name="id">The refund id.</param>
    /// <returns>The JSON.</returns>
    public static string Refund(string status = "created", string? hostRefundId = null, string id = RefundId)
    {
        return "{\"refunds\":" + RefundObject(status, hostRefundId, id) + "}";
    }

    /// <summary>Builds the answer of the refund list on its last page.</summary>
    /// <param name="refunds">The refund objects to list, already written as JSON.</param>
    /// <returns>The JSON, with no cursor for a next page.</returns>
    public static string RefundList(params string[] refunds)
    {
        return RefundListWithCursor("null", refunds);
    }

    /// <summary>Builds the answer of a refund list that has a next page.</summary>
    /// <param name="refunds">The refund objects to list, already written as JSON.</param>
    /// <returns>The JSON, with a cursor for the next page.</returns>
    public static string RefundListWithNextPage(params string[] refunds)
    {
        return RefundListWithCursor("\"RF0000NEXT\"", refunds);
    }

    /// <summary>
    /// Builds an error answer the way GoCardless writes it, with a message the plugin must never repeat.
    /// </summary>
    /// <param name="type">The error type code, written into the JSON as given.</param>
    /// <param name="reason">
    /// The error reason code, or <see langword="null"/> for an error without individual errors.
    /// </param>
    /// <param name="conflictingResourceId">
    /// The id of the conflicting resource, or <see langword="null"/> for none.
    /// </param>
    /// <returns>The JSON.</returns>
    public static string Error(string type, string? reason = null, string? conflictingResourceId = null)
    {
        var links = conflictingResourceId is null
            ? "{}"
            : "{\"conflicting_resource_id\":\"" + conflictingResourceId + "\"}";
        var errors = reason is null
            ? "[]"
            : "[{\"reason\":\"" + reason + "\",\"message\":\"" + Message + "\",\"links\":" + links + "}]";
        return "{\"error\":{\"message\":\"" + Message + "\",\"type\":\"" + type + "\",\"code\":409,\"errors\":"
            + errors + "}}";
    }

    /// <summary>
    /// Pads a JSON object with a text member it does not need, so that it is exactly the given number of bytes long.
    /// The padded object still holds everything the original did, so only its size can make a client refuse it.
    /// </summary>
    /// <param name="json">The JSON object, ASCII only, short enough to take the padding member.</param>
    /// <param name="length">The number of bytes the result has.</param>
    /// <returns>The padded JSON object.</returns>
    public static string PadTo(string json, int length)
    {
        const string head = ",\"padding\":\"";
        const string tail = "\"}";
        var filler = length - json.Length - head.Length - tail.Length + 1;
        return json[..^1] + head + new string('x', filler) + tail;
    }

    /// <summary>Builds a refund list answer with the given cursor for the next page.</summary>
    /// <param name="after">The cursor as JSON: <c>null</c> or a quoted text.</param>
    /// <param name="refunds">The refund objects to list, already written as JSON.</param>
    /// <returns>The JSON.</returns>
    private static string RefundListWithCursor(string after, string[] refunds)
    {
        return "{\"refunds\":[" + string.Join(",", refunds) + "],\"meta\":{\"cursors\":{\"before\":null,\"after\":"
            + after + "},\"limit\":500}}";
    }
}
