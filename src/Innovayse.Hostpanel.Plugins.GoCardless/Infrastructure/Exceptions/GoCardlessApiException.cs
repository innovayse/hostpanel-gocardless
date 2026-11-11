using System.Net;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions;

/// <summary>
/// A call to GoCardless failed: GoCardless refused it, answered with something unreadable, or did not answer. The message
/// names the operation, the HTTP status and GoCardless's error type and reason codes, and nothing else: no free text from
/// the response, no credential and no payer data.
/// </summary>
public sealed class GoCardlessApiException : Exception
{
    /// <summary>The error reason GoCardless gives when a call repeats an idempotency key that an earlier call already used to create a resource.</summary>
    public const string IdempotentCreationConflict = "idempotent_creation_conflict";

    /// <summary>The name of the link in an error that holds the id of the resource an idempotency conflict is about.</summary>
    public const string ConflictingResourceLink = "conflicting_resource_id";

    /// <summary>Initializes the exception.</summary>
    /// <param name="operation">What was being done, for example <c>create billing request</c>.</param>
    /// <param name="httpStatus">The HTTP status, or <see langword="null"/> when there was none (a timeout, a broken connection or an unreadable answer).</param>
    /// <param name="errorType">GoCardless's error type code, for example <c>invalid_state</c>, or <see langword="null"/> when it gave none.</param>
    /// <param name="reason">GoCardless's error reason code, for example <c>total_amount_confirmation_invalid</c>, or <see langword="null"/> when it gave none.</param>
    /// <param name="conflictingResourceId">The id GoCardless names as the resource an earlier call with the same idempotency key created, or <see langword="null"/>.</param>
    /// <param name="innerException">The exception that caused the failure, if any.</param>
    public GoCardlessApiException(
        string operation,
        HttpStatusCode? httpStatus,
        string? errorType = null,
        string? reason = null,
        string? conflictingResourceId = null,
        Exception? innerException = null)
        : base(BuildMessage(operation, httpStatus, errorType, reason), innerException)
    {
        HttpStatus = httpStatus;
        ErrorType = errorType;
        Reason = reason;
        ConflictingResourceId = conflictingResourceId;
    }

    /// <summary>Gets the HTTP status, or <see langword="null"/> when there was none.</summary>
    public HttpStatusCode? HttpStatus { get; }

    /// <summary>Gets GoCardless's error type code, or <see langword="null"/>.</summary>
    public string? ErrorType { get; }

    /// <summary>Gets GoCardless's error reason code, or <see langword="null"/>.</summary>
    public string? Reason { get; }

    /// <summary>Gets the id GoCardless names as the conflicting resource, or <see langword="null"/>.</summary>
    public string? ConflictingResourceId { get; }

    /// <summary>
    /// Gets the id of the resource an earlier call created under the same idempotency key, when this failure is exactly
    /// that conflict (HTTP 409 with the reason <see cref="IdempotentCreationConflict"/> and an id); otherwise <see langword="null"/>.
    /// </summary>
    public string? IdempotentConflictResourceId =>
        HttpStatus == HttpStatusCode.Conflict && Reason == IdempotentCreationConflict ? ConflictingResourceId : null;

    /// <summary>Builds the message from the parts that are safe to show.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="httpStatus">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="errorType">GoCardless's error type code, or <see langword="null"/>.</param>
    /// <param name="reason">GoCardless's error reason code, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    private static string BuildMessage(string operation, HttpStatusCode? httpStatus, string? errorType, string? reason)
    {
        var status = httpStatus is { } code ? $"HTTP {(int)code} {code}" : "no usable response";
        var codes = string.Join(", ", new[] { errorType, reason }.Where(c => !string.IsNullOrEmpty(c)));
        var detail = codes.Length == 0 ? string.Empty : $" ({codes})";
        return $"GoCardless {operation} failed: {status}{detail}.";
    }
}
