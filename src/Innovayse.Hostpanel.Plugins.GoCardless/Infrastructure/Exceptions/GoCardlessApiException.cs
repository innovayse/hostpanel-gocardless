using System.Net;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions;

/// <summary>
/// A call to GoCardless failed: GoCardless refused it, answered with something unreadable or from another address, or
/// did not answer. The message names the operation, the kind of failure, the HTTP status and GoCardless's error type
/// and reason codes, and nothing else: no free text from the response, no credential and no payer data, whatever the
/// response held. It carries no inner exception either, because the message of a network exception can name an address
/// or part of a request, so a timeout and a transport failure end here.
/// </summary>
internal sealed class GoCardlessApiException : Exception
{
    /// <summary>Initializes the exception.</summary>
    /// <param name="operation">What was being done, for example <c>create billing request</c>.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="httpStatus">The HTTP status, or <see langword="null"/> when there was none.</param>
    /// <param name="errorType">
    /// GoCardless's error type code, already checked for its shape, or <see langword="null"/>.
    /// </param>
    /// <param name="reason">
    /// GoCardless's error reason code, already checked for its shape, or <see langword="null"/>.
    /// </param>
    /// <param name="conflictingResourceId">
    /// The id GoCardless names as the resource an earlier call with the same idempotency key created, or
    /// <see langword="null"/>.
    /// </param>
    public GoCardlessApiException(
        string operation,
        GoCardlessFailureKind kind,
        HttpStatusCode? httpStatus = null,
        string? errorType = null,
        string? reason = null,
        string? conflictingResourceId = null)
        : base(BuildMessage(operation, kind, httpStatus, errorType, reason))
    {
        Kind = kind;
        HttpStatus = httpStatus;
        ErrorType = errorType;
        Reason = reason;
        ConflictingResourceId = conflictingResourceId;
    }

    /// <summary>Gets why the call failed.</summary>
    public GoCardlessFailureKind Kind { get; }

    /// <summary>Gets the HTTP status, or <see langword="null"/> when there was none.</summary>
    public HttpStatusCode? HttpStatus { get; }

    /// <summary>Gets GoCardless's error type code, or <see langword="null"/>.</summary>
    public string? ErrorType { get; }

    /// <summary>Gets GoCardless's error reason code, or <see langword="null"/>.</summary>
    public string? Reason { get; }

    /// <summary>Gets the id GoCardless names as the conflicting resource, or <see langword="null"/>.</summary>
    public string? ConflictingResourceId { get; }

    /// <summary>
    /// Gets a value indicating whether GoCardless answered that the resource does not exist: HTTP 404 with the error
    /// type and reason that <see cref="GoCardlessErrorCodes"/> names for it. Any other 404, such as one from a proxy or
    /// a wrong address, is not that answer.
    /// </summary>
    public bool IsResourceNotFound =>
        HttpStatus == HttpStatusCode.NotFound
        && ErrorType == GoCardlessErrorCodes.InvalidApiUsage
        && Reason == GoCardlessErrorCodes.ResourceNotFound;

    /// <summary>
    /// Gets a value indicating whether GoCardless judged the request itself invalid: HTTP 422, which is its status for a
    /// validation failure and for a resource in a state the call cannot act on.
    /// </summary>
    public bool IsInvalidRequest => HttpStatus == HttpStatusCode.UnprocessableEntity;

    /// <summary>
    /// Gets a value indicating whether GoCardless answered that the resource can no longer be cancelled: HTTP 422 or 409
    /// with the error type or reason that <see cref="GoCardlessErrorCodes"/> names for it. A conflict on an idempotency
    /// key is not that answer.
    /// </summary>
    public bool IsCancellationRefused =>
        HttpStatus is HttpStatusCode.UnprocessableEntity or HttpStatusCode.Conflict
        && IdempotentConflictResourceId is null
        && (ErrorType == GoCardlessErrorCodes.InvalidState || Reason == GoCardlessErrorCodes.CancellationFailed);

    /// <summary>
    /// Gets the id of the resource an earlier call created under the same idempotency key, when this failure is exactly
    /// that conflict (HTTP 409 with the reason that <see cref="GoCardlessErrorCodes"/> names, and an id); otherwise
    /// <see langword="null"/>, which is the case for every other failure.
    /// </summary>
    public string? IdempotentConflictResourceId =>
        HttpStatus == HttpStatusCode.Conflict && Reason == GoCardlessErrorCodes.IdempotentCreationConflict
            ? ConflictingResourceId
            : null;

    /// <summary>Builds the message from the parts that are safe to show.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="httpStatus">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="errorType">GoCardless's error type code, or <see langword="null"/>.</param>
    /// <param name="reason">GoCardless's error reason code, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined kind.</exception>
    private static string BuildMessage(
        string operation, GoCardlessFailureKind kind, HttpStatusCode? httpStatus, string? errorType, string? reason)
    {
        var status = httpStatus is { } code ? $", HTTP {(int)code} {code}" : string.Empty;
        var codes = string.Join(", ", new[] { errorType, reason }.Where(c => !string.IsNullOrEmpty(c)));
        var detail = codes.Length == 0 ? string.Empty : $" ({codes})";
        return $"GoCardless {operation} failed: {Describe(kind)}{status}{detail}.";
    }

    /// <summary>Names a kind of failure in words, so a message reads without a lookup of the enum.</summary>
    /// <param name="kind">Why the call failed.</param>
    /// <returns>The words.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined kind.</exception>
    private static string Describe(GoCardlessFailureKind kind)
    {
        return kind switch
        {
            GoCardlessFailureKind.VendorError => "refused",
            GoCardlessFailureKind.UnreadableBody => "unreadable answer",
            GoCardlessFailureKind.Timeout => "timed out",
            GoCardlessFailureKind.Transport => "could not be reached",
            GoCardlessFailureKind.RedirectedAway => "answered from another address",
            GoCardlessFailureKind.RateLimited => "rate limited",
            GoCardlessFailureKind.ServerError => "server error",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown GoCardless failure kind."),
        };
    }
}
