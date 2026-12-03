using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.GoCardless.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure;

/// <summary>
/// Low-level HTTP client for the GoCardless API calls this plugin uses: billing requests and their hosted page flows,
/// payments and refunds. It turns every failure into a <see cref="GoCardlessApiException"/> and never logs or reports
/// the access token or a response body. Through <see cref="PluginHttp"/> an answer is read only up to
/// <see cref="MaxResponseBytes"/>, a call has <see cref="RequestTimeout"/> on its clock, and an answer is believed only
/// when it comes from the host that was called.
/// </summary>
internal sealed class GoCardlessApiClient : IGoCardlessApi
{
    /// <summary>
    /// The most bytes of an answer the client reads, for a success and for a failure alike; the answers it expects are
    /// a few kilobytes at most, and the largest is a list of up to 500 refunds.
    /// </summary>
    public const int MaxResponseBytes = 1024 * 1024;

    /// <summary>The scheme the access token is sent under.</summary>
    private const string BearerScheme = "Bearer";

    /// <summary>The header that makes a repeated create call a no-op at GoCardless.</summary>
    private const string IdempotencyHeader = "Idempotency-Key";

    /// <summary>The header that pins the API version this plugin was written against.</summary>
    private const string VersionHeader = "GoCardless-Version";

    /// <summary>The API version this plugin was written against.</summary>
    private const string ApiVersion = "2015-07-06";

    /// <summary>The body of an action such as a cancel: GoCardless wraps an action's fields under <c>data</c>.</summary>
    private const string EmptyActionBody = "{\"data\":{}}";

    /// <summary>The media type of every request body and answer.</summary>
    private const string JsonMediaType = "application/json";

    /// <summary>The warning for a call that took longer than <see cref="RequestTimeout"/>.</summary>
    private const string TimeoutTemplate = "GoCardless {Operation} timed out";

    /// <summary>The warning for a call that did not complete; it names the fault, not the transport's words.</summary>
    private const string TransportTemplate = "GoCardless {Operation} could not reach GoCardless: {Reason}";

    /// <summary>The warning for an answer that came from another address than the one called.</summary>
    private const string UnexpectedHostTemplate = "GoCardless {Operation} was answered from a host that was not called";

    /// <summary>The longest one call may take, to its headers and again to its whole body, before a timeout.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How the JSON bodies of GoCardless are written and read. The options are the defaults on purpose: every wire name
    /// is pinned by an attribute on the wire record, so no naming policy and no case folding is wanted.
    /// </summary>
    private static readonly JsonSerializerOptions JsonOptions = new();

    /// <summary>HTTP client used for every call to GoCardless.</summary>
    private readonly HttpClient _http;

    /// <summary>The environment the client talks to; it decides the API host.</summary>
    private readonly GoCardlessMode _mode;

    /// <summary>
    /// The access token every call is authorised with; never written to a log or an exception message.
    /// </summary>
    private readonly string _accessToken;

    /// <summary>Structured logger; the token and bodies are never logged.</summary>
    private readonly ILogger _logger;

    /// <summary>Sends the calls, reads the answers within a limit and checks where an answer came from.</summary>
    private readonly PluginHttp _pluginHttp;

    /// <summary>Initializes the client.</summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="mode">The environment, which decides the API host.</param>
    /// <param name="accessToken">The GoCardless access token of that environment.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="time">The clock the request timeout runs on, handed to <see cref="PluginHttp"/>.</param>
    public GoCardlessApiClient(
        HttpClient http, GoCardlessMode mode, string accessToken, ILogger logger, TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);

        _http = http;
        _mode = mode;
        _accessToken = accessToken;
        _logger = logger;
        _pluginHttp = new PluginHttp(time);
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<GoCardlessBillingRequest> CreateBillingRequestAsync(
        PaymentInstruction instruction,
        GoCardlessCurrency currency,
        bool bankDebitFallback,
        string idempotencyKey,
        CancellationToken ct)
    {
        const string operation = GoCardlessOperations.CreateBillingRequest;
        var body = Json(GoCardlessCreateBillingRequestWire.From(instruction, currency, bankDebitFallback));
        try
        {
            var text = await SendAsync(
                HttpMethod.Post, GoCardlessEndpoints.BillingRequests, operation, body, idempotencyKey, ct);
            return Read<GoCardlessBillingRequestWire>(text, GoCardlessMembers.BillingRequests, operation).ToDomain();
        }
        catch (GoCardlessApiException ex) when (ex.IdempotentConflictResourceId is { } existing)
        {
            // A repeat of a call that already created the billing request: that billing request is the answer.
            return await GetBillingRequestAsync(existing, ct);
        }
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<string?> CreateFlowAsync(
        string billingRequestId, string returnUrl, GoCardlessPrefill prefill, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.CreateFlow;
        var body = Json(GoCardlessCreateFlowWire.From(billingRequestId, returnUrl, prefill));
        var text = await SendAsync(HttpMethod.Post, GoCardlessEndpoints.BillingRequestFlows, operation, body, null, ct);
        return Read<GoCardlessFlowWire>(text, GoCardlessMembers.BillingRequestFlows, operation).AuthorisationUrl;
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<GoCardlessBillingRequest> GetBillingRequestAsync(string billingRequestId, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.GetBillingRequest;
        var path = GoCardlessEndpoints.BillingRequest(billingRequestId);
        var text = await SendAsync(HttpMethod.Get, path, operation, null, null, ct);
        return Read<GoCardlessBillingRequestWire>(text, GoCardlessMembers.BillingRequests, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<GoCardlessPayment> GetPaymentAsync(string paymentId, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.GetPayment;
        var text = await SendAsync(HttpMethod.Get, GoCardlessEndpoints.Payment(paymentId), operation, null, null, ct);
        return Read<GoCardlessPaymentWire>(text, GoCardlessMembers.Payments, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<GoCardlessRefund> CreateRefundAsync(
        string paymentId,
        long amountMinor,
        long totalAmountConfirmation,
        string hostRefundId,
        string idempotencyKey,
        CancellationToken ct)
    {
        const string operation = GoCardlessOperations.CreateRefund;
        var body = Json(GoCardlessCreateRefundWire.From(paymentId, amountMinor, totalAmountConfirmation, hostRefundId));
        try
        {
            var text = await SendAsync(
                HttpMethod.Post, GoCardlessEndpoints.Refunds, operation, body, idempotencyKey, ct);
            return Read<GoCardlessRefundWire>(text, GoCardlessMembers.Refunds, operation).ToDomain();
        }
        catch (GoCardlessApiException ex) when (ex.IdempotentConflictResourceId is { } existing)
        {
            // A repeat of a call that already created the refund: that refund is the answer. GoCardless names the
            // existing resource for every create call that meets its own idempotency key, and the key of a refund is a
            // digest of the host's refund id.
            return await GetRefundAsync(existing, ct);
        }
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<GoCardlessRefundPage> ListRefundsAsync(string paymentId, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.ListRefunds;
        var path = GoCardlessEndpoints.RefundList(paymentId);
        var text = await SendAsync(HttpMethod.Get, path, operation, null, null, ct);
        return Read<GoCardlessRefundListWire>(text, null, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<GoCardlessBillingRequest> CreateMandateRequestAsync(
        string customerId, GoCardlessCurrency currency, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.CreateMandateRequest;
        var body = Json(GoCardlessCreateBillingRequestWire.ForMandate(customerId, currency));

        // No idempotency key: every attempt to save a method is its own billing request, and a repeated key would hand
        // a later attempt the finished one of an earlier attempt.
        var text = await SendAsync(HttpMethod.Post, GoCardlessEndpoints.BillingRequests, operation, body, null, ct);
        return Read<GoCardlessBillingRequestWire>(text, GoCardlessMembers.BillingRequests, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<string> CreateCustomerAsync(
        string clientReference, string? email, string idempotencyKey, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.CreateCustomer;
        var body = Json(GoCardlessCreateCustomerWire.From(clientReference, email));
        try
        {
            var text = await SendAsync(
                HttpMethod.Post, GoCardlessEndpoints.Customers, operation, body, idempotencyKey, ct);
            var customer = Read<GoCardlessCustomerWire>(text, GoCardlessMembers.Customers, operation);
            return string.IsNullOrEmpty(customer.Id)
                ? throw new GoCardlessApiException(operation, GoCardlessFailureKind.UnreadableBody)
                : customer.Id;
        }
        catch (GoCardlessApiException ex) when (ex.IdempotentConflictResourceId is { } existing)
        {
            // A repeat of a call that already created the customer: that customer is the answer.
            return existing;
        }
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<GoCardlessCustomer> GetCustomerAsync(string customerId, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.GetCustomer;
        var text = await SendAsync(
            HttpMethod.Get, GoCardlessEndpoints.Customer(customerId), operation, null, null, ct);
        return Read<GoCardlessCustomerWire>(text, GoCardlessMembers.Customers, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task SetDefaultMandateAsync(string customerId, string mandateId, CancellationToken ct)
    {
        var body = Json(GoCardlessCreateCustomerWire.ForDefaultMandate(mandateId));
        await SendAsync(
            HttpMethod.Put, GoCardlessEndpoints.Customer(customerId), GoCardlessOperations.UpdateCustomer, body, null, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<GoCardlessMandate> GetMandateAsync(string mandateId, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.GetMandate;
        var text = await SendAsync(
            HttpMethod.Get, GoCardlessEndpoints.Mandate(mandateId), operation, null, null, ct);
        return Read<GoCardlessMandateWire>(text, GoCardlessMembers.Mandates, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<IReadOnlyList<GoCardlessMandate>> ListMandatesAsync(string customerId, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.ListMandates;
        var text = await SendAsync(
            HttpMethod.Get, GoCardlessEndpoints.MandateList(customerId), operation, null, null, ct);
        return Read<GoCardlessMandateListWire>(text, null, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<IReadOnlyList<GoCardlessBankAccount>> ListBankAccountsAsync(
        string customerId, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.ListBankAccounts;
        var text = await SendAsync(
            HttpMethod.Get, GoCardlessEndpoints.BankAccountList(customerId), operation, null, null, ct);
        return Read<GoCardlessBankAccountListWire>(text, null, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call for another reason, or could not be reached.</exception>
    public Task<bool> CancelMandateAsync(string mandateId, CancellationToken ct)
    {
        return CancelAsync(GoCardlessEndpoints.MandateCancel(mandateId), GoCardlessOperations.CancelMandate, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<GoCardlessPayment?> CreateMandatePaymentAsync(
        string mandateId,
        long amountMinor,
        GoCardlessCurrency currency,
        string description,
        string chargeKey,
        string idempotencyKey,
        CancellationToken ct)
    {
        const string operation = GoCardlessOperations.CreateMandatePayment;
        var body = Json(GoCardlessCreatePaymentWire.From(mandateId, amountMinor, currency, description, chargeKey));
        try
        {
            var text = await SendAsync(
                HttpMethod.Post, GoCardlessEndpoints.Payments, operation, body, idempotencyKey, ct);
            return Read<GoCardlessPaymentWire>(text, GoCardlessMembers.Payments, operation).ToDomain();
        }
        catch (GoCardlessApiException ex) when (ex.IdempotentConflictResourceId is { } existing)
        {
            // A repeat of a call that already created the payment: that payment is the answer.
            return await GetPaymentAsync(existing, ct);
        }
        catch (GoCardlessApiException ex) when (ex.IsInvalidRequest)
        {
            // GoCardless judged the payment itself invalid, for example against a cancelled mandate or in a currency the
            // mandate's scheme does not take. That is a refusal of this charge, not a fault.
            return null;
        }
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<GoCardlessPaymentPage> ListPaymentsAsync(string customerId, string? after, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.ListPayments;
        var path = GoCardlessEndpoints.PaymentList(customerId, after);
        var text = await SendAsync(HttpMethod.Get, path, operation, null, null, ct);
        return Read<GoCardlessPaymentListWire>(text, null, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<GoCardlessBillingRequestPage> ListBillingRequestsAsync(
        string customerId, string? after, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.ListBillingRequests;
        var path = GoCardlessEndpoints.BillingRequestList(customerId, after);
        var text = await SendAsync(HttpMethod.Get, path, operation, null, null, ct);
        return Read<GoCardlessBillingRequestListWire>(text, null, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call for another reason, or could not be reached.</exception>
    public Task<bool> CancelBillingRequestAsync(string billingRequestId, CancellationToken ct)
    {
        return CancelAsync(
            GoCardlessEndpoints.BillingRequestCancel(billingRequestId), GoCardlessOperations.CancelBillingRequest, ct);
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call for another reason, or could not be reached.</exception>
    public Task<bool> CancelPaymentAsync(string paymentId, CancellationToken ct)
    {
        return CancelAsync(GoCardlessEndpoints.PaymentCancel(paymentId), GoCardlessOperations.CancelPayment, ct);
    }

    /// <inheritdoc/>
    public async Task<GoCardlessConnectionState> CheckConnectionAsync(CancellationToken ct)
    {
        try
        {
            await SendAsync(
                HttpMethod.Get, GoCardlessEndpoints.CreditorProbe, GoCardlessOperations.ListCreditors, null, null, ct);
            return GoCardlessConnectionState.Connected;
        }
        catch (GoCardlessApiException ex)
        {
            return StateOf(ex);
        }
    }

    /// <summary>Tells how a failed connection read ended, so the status report can word it without a message.</summary>
    /// <param name="failure">The failure.</param>
    /// <returns>Refused for a token GoCardless does not accept, rate limited, or unavailable.</returns>
    private static GoCardlessConnectionState StateOf(GoCardlessApiException failure)
    {
        if (failure.Kind == GoCardlessFailureKind.RateLimited)
        {
            return GoCardlessConnectionState.RateLimited;
        }

        return failure.HttpStatus is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
            ? GoCardlessConnectionState.Refused
            : GoCardlessConnectionState.Unavailable;
    }

    /// <summary>Sends a cancel action and tells whether GoCardless carried it out.</summary>
    /// <param name="path">The path of the cancel action.</param>
    /// <param name="operation">What is being done, for the error message.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <see langword="true"/> when cancelled, <see langword="false"/> when GoCardless says the resource can no longer be
    /// cancelled.
    /// </returns>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call for another reason, or could not be reached.</exception>
    private async Task<bool> CancelAsync(string path, string operation, CancellationToken ct)
    {
        try
        {
            await SendAsync(HttpMethod.Post, path, operation, EmptyActionBody, null, ct);
            return true;
        }
        catch (GoCardlessApiException ex) when (ex.IsCancellationRefused)
        {
            return false;
        }
    }

    /// <summary>Writes a request body as JSON.</summary>
    /// <typeparam name="T">The wire record of the body.</typeparam>
    /// <param name="body">The body.</param>
    /// <returns>The JSON text.</returns>
    private static string Json<T>(T body)
    {
        return JsonSerializer.Serialize(body, JsonOptions);
    }

    /// <summary>
    /// Reads a body into a wire record. This is the one place a body is parsed, so a body that is not JSON is handled
    /// the same way for a success answer and for an error page.
    /// </summary>
    /// <typeparam name="T">The wire record.</typeparam>
    /// <param name="text">The response body text.</param>
    /// <param name="member">
    /// The member that holds the record, or <see langword="null"/> when the record is the body.
    /// </param>
    /// <returns>The record, or <see langword="null"/> when the body is not JSON or lacks the member.</returns>
    private static T? TryRead<T>(string text, string? member)
        where T : class
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (member is null)
            {
                return root.Deserialize<T>(JsonOptions);
            }

            return root.TryGetProperty(member, out var resource) && resource.ValueKind == JsonValueKind.Object
                ? resource.Deserialize<T>(JsonOptions)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Reads a success body into a wire record. GoCardless wraps every resource under its plural name.
    /// </summary>
    /// <typeparam name="T">The wire record.</typeparam>
    /// <param name="text">The response body text.</param>
    /// <param name="member">
    /// The member that holds the record, or <see langword="null"/> when the record is the body.
    /// </param>
    /// <param name="operation">What was being done, for the error message.</param>
    /// <returns>The record.</returns>
    /// <exception cref="GoCardlessApiException">The body is not the JSON the call promises.</exception>
    private static T Read<T>(string text, string? member, string operation)
        where T : class
    {
        return TryRead<T>(text, member)
            ?? throw new GoCardlessApiException(operation, GoCardlessFailureKind.UnreadableBody);
    }

    /// <summary>Reads one refund, the one an idempotency conflict names.</summary>
    /// <param name="refundId">The refund id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refund.</returns>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    private async Task<GoCardlessRefund> GetRefundAsync(string refundId, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.GetRefund;
        var text = await SendAsync(HttpMethod.Get, GoCardlessEndpoints.Refund(refundId), operation, null, null, ct);
        return Read<GoCardlessRefundWire>(text, GoCardlessMembers.Refunds, operation).ToDomain();
    }

    /// <summary>Sends an authorised call and returns the body of a success answer.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path and query below the API host.</param>
    /// <param name="operation">What is being done, for the error message.</param>
    /// <param name="jsonBody">The JSON body, or <see langword="null"/> for none.</param>
    /// <param name="idempotencyKey">The <c>Idempotency-Key</c>, or <see langword="null"/> for none.</param>
    /// <param name="ct">
    /// Cancellation token of the caller; a cancellation the caller asked for stays a cancellation.
    /// </param>
    /// <returns>The response body text.</returns>
    /// <exception cref="GoCardlessApiException">
    /// GoCardless answered with a failure status, answered from another host, answered with more than
    /// <see cref="MaxResponseBytes"/>, or could not be reached in time.
    /// </exception>
    private async Task<string> SendAsync(
        HttpMethod method,
        string path,
        string operation,
        string? jsonBody,
        string? idempotencyKey,
        CancellationToken ct)
    {
        var address = new Uri(GoCardlessEndpoints.BaseAddress(_mode) + path);
        using var request = new HttpRequestMessage(method, address);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        request.Headers.Authorization = new AuthenticationHeaderValue(BearerScheme, _accessToken);
        request.Headers.TryAddWithoutValidation(VersionHeader, ApiVersion);
        if (idempotencyKey is not null)
        {
            request.Headers.TryAddWithoutValidation(IdempotencyHeader, idempotencyKey);
        }

        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, JsonMediaType);
        }

        HttpStatusCode? status = null;
        try
        {
            using var response = await _pluginHttp.SendAsync(_http, request, RequestTimeout, ct);
            status = response.StatusCode;
            PluginHttp.EnsureFinalHost(response, address);
            var bytes = await _pluginHttp.ReadBoundedAsync(response, MaxResponseBytes, RequestTimeout, ct);
            var text = Encoding.UTF8.GetString(bytes);
            if (response.IsSuccessStatusCode)
            {
                return text;
            }

            throw Failure(operation, response.StatusCode, text);
        }
        catch (PluginHttpException ex)
        {
            throw Translate(ex, operation, status);
        }
    }

    /// <summary>
    /// Turns a fault of <see cref="PluginHttp"/> into the exception of this plugin. This is the one place the faults
    /// are mapped. The cause is dropped: it names nothing the message needs, and a network exception can carry parts of
    /// the request.
    /// </summary>
    /// <param name="fault">The fault.</param>
    /// <param name="operation">What was being done.</param>
    /// <param name="status">
    /// The HTTP status of the answer when its headers had arrived, or <see langword="null"/> when they had not.
    /// </param>
    /// <returns>The exception to throw.</returns>
    private GoCardlessApiException Translate(PluginHttpException fault, string operation, HttpStatusCode? status)
    {
        switch (fault.Fault)
        {
            case PluginHttpFault.TooLarge:
                return new GoCardlessApiException(operation, GoCardlessFailureKind.UnreadableBody, status);
            case PluginHttpFault.UnexpectedHost:
                _logger.LogWarning(UnexpectedHostTemplate, operation);
                return new GoCardlessApiException(operation, GoCardlessFailureKind.RedirectedAway, status);
            case PluginHttpFault.TimedOut:
                _logger.LogWarning(TimeoutTemplate, operation);
                return new GoCardlessApiException(operation, GoCardlessFailureKind.Timeout);
            default:
                _logger.LogWarning(TransportTemplate, operation, fault.Fault);
                return new GoCardlessApiException(operation, GoCardlessFailureKind.Transport);
        }
    }

    /// <summary>
    /// Tells the kind of failure an HTTP status is: too many calls, a fault of GoCardless, or a refusal.
    /// </summary>
    /// <param name="status">The HTTP status of a failure answer.</param>
    /// <returns>The kind.</returns>
    private static GoCardlessFailureKind KindOf(HttpStatusCode status)
    {
        return status switch
        {
            HttpStatusCode.TooManyRequests => GoCardlessFailureKind.RateLimited,
            >= HttpStatusCode.InternalServerError => GoCardlessFailureKind.ServerError,
            _ => GoCardlessFailureKind.VendorError,
        };
    }

    /// <summary>
    /// Builds the exception for a failure answer, taking only the error type and reason codes from the body, and only
    /// when they have the shape of a code.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="text">The response body text; read for the codes and discarded.</param>
    /// <returns>The exception.</returns>
    private GoCardlessApiException Failure(string operation, HttpStatusCode status, string text)
    {
        var error = TryRead<GoCardlessErrorWire>(text, null)?.Error;
        var first = error?.Errors?.FirstOrDefault();
        var errorType = GoCardlessErrorCodes.Accept(error?.Type);
        var reason = GoCardlessErrorCodes.Accept(first?.Reason);
        string? conflictingResourceId = null;
        first?.Links?.TryGetValue(GoCardlessMembers.ConflictingResourceId, out conflictingResourceId);

        _logger.LogWarning(
            "GoCardless {Operation} answered HTTP {Status} {ErrorType} {Reason}",
            operation,
            (int)status,
            errorType,
            reason);
        return new GoCardlessApiException(
            operation, KindOf(status), status, errorType, reason, conflictingResourceId);
    }
}
