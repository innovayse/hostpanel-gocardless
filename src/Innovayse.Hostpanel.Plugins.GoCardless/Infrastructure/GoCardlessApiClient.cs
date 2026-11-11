using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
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
/// the access token or a response body.
/// </summary>
internal sealed class GoCardlessApiClient : IGoCardlessApi
{
    /// <summary>The scheme the access token is sent under.</summary>
    private const string BearerScheme = "Bearer";

    /// <summary>The header that makes a repeated create call a no-op at GoCardless.</summary>
    private const string IdempotencyHeader = "Idempotency-Key";

    /// <summary>The header that pins the API version this plugin was written against.</summary>
    private const string VersionHeader = "GoCardless-Version";

    /// <summary>The API version this plugin was written against.</summary>
    private const string ApiVersion = "2015-07-06";

    /// <summary>The media type of every request body and answer.</summary>
    private const string JsonMediaType = "application/json";

    /// <summary>The longest one call to GoCardless may take before it counts as a timeout.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>How the JSON answers of GoCardless are read: property names are given on the wire records.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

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

    /// <summary>The clock the request timeout runs on, so a test can drive it.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes the client.</summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="mode">The environment, which decides the API host.</param>
    /// <param name="accessToken">The GoCardless access token of that environment.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="time">The clock the request timeout runs on.</param>
    public GoCardlessApiClient(
        HttpClient http, GoCardlessMode mode, string accessToken, ILogger logger, TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);

        _http = http;
        _mode = mode;
        _accessToken = accessToken;
        _logger = logger;
        _time = time;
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
        var body = GoCardlessRequests.CreateBillingRequest(instruction, currency, bankDebitFallback);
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
    public async Task<string?> CreateFlowAsync(string billingRequestId, string returnUrl, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.CreateFlow;
        var body = GoCardlessRequests.CreateFlow(billingRequestId, returnUrl);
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
        var body = GoCardlessRequests.Refund(paymentId, amountMinor, totalAmountConfirmation, hostRefundId);
        var text = await SendAsync(HttpMethod.Post, GoCardlessEndpoints.Refunds, operation, body, idempotencyKey, ct);
        return Read<GoCardlessRefundWire>(text, GoCardlessMembers.Refunds, operation).ToDomain();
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
    /// GoCardless answered with a failure status, or could not be reached in time.
    /// </exception>
    private async Task<string> SendAsync(
        HttpMethod method,
        string path,
        string operation,
        string? jsonBody,
        string? idempotencyKey,
        CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, new Uri(GoCardlessEndpoints.BaseAddress(_mode) + path));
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

        using var timer = new CancellationTokenSource(RequestTimeout, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timer.Token);
        try
        {
            using var response = await _http.SendAsync(request, linked.Token);
            var text = await response.Content.ReadAsStringAsync(linked.Token);
            if (response.IsSuccessStatusCode)
            {
                return text;
            }

            throw Failure(operation, response.StatusCode, text);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            // Only the timeout fired: the caller did not cancel.
            _logger.LogWarning("GoCardless {Operation} timed out", operation);
            throw new GoCardlessApiException(operation, GoCardlessFailureKind.Timeout, innerException: ex);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(
                "GoCardless {Operation} could not reach GoCardless: {Reason}", operation, ex.GetType().Name);
            throw new GoCardlessApiException(operation, GoCardlessFailureKind.Transport, innerException: ex);
        }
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
            operation, GoCardlessFailureKind.VendorError, status, errorType, reason, conflictingResourceId);
    }
}
