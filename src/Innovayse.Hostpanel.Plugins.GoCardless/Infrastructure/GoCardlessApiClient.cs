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
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure;

/// <summary>
/// Low-level HTTP client for the GoCardless API calls this plugin uses: billing requests and their hosted page flows,
/// payments and refunds. It turns every failure into a <see cref="GoCardlessApiException"/> and never logs or reports the
/// access token or a response body.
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

    /// <summary>The member of an answer that holds a billing request.</summary>
    private const string BillingRequestsMember = "billing_requests";

    /// <summary>The member of an answer that holds a billing request flow.</summary>
    private const string BillingRequestFlowsMember = "billing_request_flows";

    /// <summary>The member of an answer that holds a payment.</summary>
    private const string PaymentsMember = "payments";

    /// <summary>The member of an answer that holds a refund, or the refunds of a list.</summary>
    private const string RefundsMember = "refunds";

    /// <summary>The longest one call to GoCardless may take before it counts as a transport failure.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>How the JSON answers of GoCardless are read: property names are given on the wire records.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>HTTP client used for every call to GoCardless.</summary>
    private readonly HttpClient _http;

    /// <summary>The environment the client talks to; it decides the API host.</summary>
    private readonly GoCardlessMode _mode;

    /// <summary>The access token every call is authorised with; never written to a log or an exception message.</summary>
    private readonly string _accessToken;

    /// <summary>Structured logger; the token and bodies are never logged.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the client.</summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="mode">The environment, which decides the API host.</param>
    /// <param name="accessToken">The GoCardless access token of that environment.</param>
    /// <param name="logger">Structured logger.</param>
    public GoCardlessApiClient(HttpClient http, GoCardlessMode mode, string accessToken, ILogger logger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);

        _http = http;
        _mode = mode;
        _accessToken = accessToken;
        _logger = logger;
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<GoCardlessBillingRequest> CreateBillingRequestAsync(
        PaymentInstruction instruction, GoCardlessCurrency currency, bool bankDebitFallback, string idempotencyKey, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.CreateBillingRequest;
        var body = GoCardlessRequests.CreateBillingRequest(instruction, currency, bankDebitFallback);
        try
        {
            var text = await SendAsync(HttpMethod.Post, GoCardlessEndpoints.BillingRequests, operation, body, idempotencyKey, ct);
            return Read<GoCardlessBillingRequestWire>(text, BillingRequestsMember, operation).ToDomain();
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
        return Read<GoCardlessFlowWire>(text, BillingRequestFlowsMember, operation).AuthorisationUrl;
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<GoCardlessBillingRequest> GetBillingRequestAsync(string billingRequestId, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.GetBillingRequest;
        var text = await SendAsync(HttpMethod.Get, GoCardlessEndpoints.BillingRequest(billingRequestId), operation, null, null, ct);
        return Read<GoCardlessBillingRequestWire>(text, BillingRequestsMember, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<GoCardlessPayment> GetPaymentAsync(string paymentId, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.GetPayment;
        var text = await SendAsync(HttpMethod.Get, GoCardlessEndpoints.Payment(paymentId), operation, null, null, ct);
        return Read<GoCardlessPaymentWire>(text, PaymentsMember, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<GoCardlessRefund> CreateRefundAsync(
        string paymentId, long amountMinor, long totalAmountConfirmation, string hostRefundId, string idempotencyKey, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.CreateRefund;
        var body = GoCardlessRequests.Refund(paymentId, amountMinor, totalAmountConfirmation, hostRefundId);
        var text = await SendAsync(HttpMethod.Post, GoCardlessEndpoints.Refunds, operation, body, idempotencyKey, ct);
        return Read<GoCardlessRefundWire>(text, RefundsMember, operation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="GoCardlessApiException">GoCardless refused the call or could not be reached.</exception>
    public async Task<GoCardlessRefundPage> ListRefundsAsync(string paymentId, CancellationToken ct)
    {
        const string operation = GoCardlessOperations.ListRefunds;
        var text = await SendAsync(HttpMethod.Get, GoCardlessEndpoints.RefundList(paymentId), operation, null, null, ct);
        return Parse<GoCardlessRefundListWire>(text, operation).ToDomain();
    }

    /// <summary>Reads a success body into a wire record.</summary>
    /// <typeparam name="T">The wire record.</typeparam>
    /// <param name="text">The response body text.</param>
    /// <param name="operation">What was being done, for the error message.</param>
    /// <returns>The record.</returns>
    /// <exception cref="GoCardlessApiException">The body is not the JSON the call promises.</exception>
    private static T Parse<T>(string text, string operation)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(text, JsonOptions) ?? throw new GoCardlessApiException(operation, null);
        }
        catch (JsonException ex)
        {
            throw new GoCardlessApiException(operation, null, innerException: ex);
        }
    }

    /// <summary>Reads one resource out of its member in a success body. GoCardless wraps every resource under its plural name.</summary>
    /// <typeparam name="T">The wire record of the resource.</typeparam>
    /// <param name="text">The response body text.</param>
    /// <param name="member">The member that holds the resource.</param>
    /// <param name="operation">What was being done, for the error message.</param>
    /// <returns>The record.</returns>
    /// <exception cref="GoCardlessApiException">The body is not the JSON the call promises.</exception>
    private static T Read<T>(string text, string member, string operation)
        where T : class
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty(member, out var resource)
                && resource.ValueKind == JsonValueKind.Object)
            {
                return resource.Deserialize<T>(JsonOptions) ?? throw new GoCardlessApiException(operation, null);
            }

            throw new GoCardlessApiException(operation, null);
        }
        catch (JsonException ex)
        {
            throw new GoCardlessApiException(operation, null, innerException: ex);
        }
    }

    /// <summary>Sends an authorised call and returns the body of a success answer.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path and query below the API host.</param>
    /// <param name="operation">What is being done, for the error message.</param>
    /// <param name="jsonBody">The JSON body, or <see langword="null"/> for none.</param>
    /// <param name="idempotencyKey">The <c>Idempotency-Key</c>, or <see langword="null"/> for none.</param>
    /// <param name="ct">Cancellation token of the caller; a cancellation the caller asked for stays a cancellation.</param>
    /// <returns>The response body text.</returns>
    /// <exception cref="GoCardlessApiException">GoCardless answered with a failure status, or could not be reached in time.</exception>
    private async Task<string> SendAsync(
        HttpMethod method, string path, string operation, string? jsonBody, string? idempotencyKey, CancellationToken ct)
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

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(RequestTimeout);
        try
        {
            using var response = await _http.SendAsync(request, timeout.Token);
            var text = await response.Content.ReadAsStringAsync(timeout.Token);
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
            throw new GoCardlessApiException(operation, null, innerException: ex);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning("GoCardless {Operation} could not reach GoCardless: {Reason}", operation, ex.GetType().Name);
            throw new GoCardlessApiException(operation, null, innerException: ex);
        }
    }

    /// <summary>Builds the exception for a failure answer, taking only the error type and reason codes from the body.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="text">The response body text; read for the codes and discarded.</param>
    /// <returns>The exception.</returns>
    private GoCardlessApiException Failure(string operation, HttpStatusCode status, string text)
    {
        GoCardlessErrorBodyWire? error = null;
        try
        {
            error = JsonSerializer.Deserialize<GoCardlessErrorWire>(text, JsonOptions)?.Error;
        }
        catch (JsonException)
        {
            // An HTML or empty error page: the status alone is reported.
        }

        var first = error?.Errors?.FirstOrDefault();
        string? conflictingResourceId = null;
        first?.Links?.TryGetValue(GoCardlessApiException.ConflictingResourceLink, out conflictingResourceId);

        _logger.LogWarning("GoCardless {Operation} answered HTTP {Status} {ErrorType} {Reason}", operation, (int)status, error?.Type, first?.Reason);
        return new GoCardlessApiException(operation, status, error?.Type, first?.Reason, conflictingResourceId);
    }
}
