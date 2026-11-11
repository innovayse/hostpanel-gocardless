using System.Net;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions;

/// <summary>
/// A call to GoCardless failed: GoCardless refused it, answered with something unreadable, did not answer, or answered
/// something the plugin will not act on. The message names the operation, the kind of failure, the HTTP status and
/// GoCardless's error type and reason codes, and nothing else: no free text from the response, no credential and no
/// payer data.
/// </summary>
internal sealed class GoCardlessApiException : Exception
{
    /// <summary>The error type GoCardless gives for a request that names something that does not exist.</summary>
    public const string InvalidApiUsage = "invalid_api_usage";

    /// <summary>The error reason GoCardless gives for a resource that does not exist.</summary>
    public const string ResourceNotFound = "resource_not_found";

    /// <summary>
    /// The error reason GoCardless gives when a call repeats an idempotency key that an earlier call already used to
    /// create a resource.
    /// </summary>
    public const string IdempotentCreationConflict = "idempotent_creation_conflict";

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
    /// <param name="innerException">The exception that caused the failure, if any.</param>
    public GoCardlessApiException(
        string operation,
        GoCardlessFailureKind kind,
        HttpStatusCode? httpStatus = null,
        string? errorType = null,
        string? reason = null,
        string? conflictingResourceId = null,
        Exception? innerException = null)
        : base(BuildMessage(operation, kind, httpStatus, errorType, reason), innerException)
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
    /// Gets a value indicating whether GoCardless answered that the
    /// resource does not exist: HTTP 404 with the error type
    /// <see cref="InvalidApiUsage"/> and the reason <see cref="ResourceNotFound"/>. Any other 404, such as one from a
    /// proxy or a wrong address, is not that answer.
    /// </summary>
    public bool IsResourceNotFound =>
        HttpStatus == HttpStatusCode.NotFound && ErrorType == InvalidApiUsage && Reason == ResourceNotFound;

    /// <summary>
    /// Gets the id of the resource an earlier call created under the same idempotency key, when this failure is exactly
    /// that conflict (HTTP 409 with the reason <see cref="IdempotentCreationConflict"/> and an id); otherwise
    /// <see langword="null"/>.
    /// </summary>
    public string? IdempotentConflictResourceId =>
        HttpStatus == HttpStatusCode.Conflict && Reason == IdempotentCreationConflict ? ConflictingResourceId : null;

    /// <summary>Builds the message from the parts that are safe to show.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="httpStatus">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="errorType">GoCardless's error type code, or <see langword="null"/>.</param>
    /// <param name="reason">GoCardless's error reason code, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    private static string BuildMessage(
        string operation, GoCardlessFailureKind kind, HttpStatusCode? httpStatus, string? errorType, string? reason)
    {
        var status = httpStatus is { } code ? $", HTTP {(int)code} {code}" : string.Empty;
        var codes = string.Join(", ", new[] { errorType, reason }.Where(c => !string.IsNullOrEmpty(c)));
        var detail = codes.Length == 0 ? string.Empty : $" ({codes})";
        return $"GoCardless {operation} failed: {kind}{status}{detail}.";
    }
}
