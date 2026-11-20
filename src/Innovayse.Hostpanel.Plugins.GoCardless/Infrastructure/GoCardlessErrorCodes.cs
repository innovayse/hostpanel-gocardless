namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure;

/// <summary>
/// Names the error codes GoCardless sends that this plugin acts on, and checks every code before it enters a message or
/// a log line, so a body that carries free text, a line break or a credential in a code field is never repeated.
/// </summary>
internal static class GoCardlessErrorCodes
{
    /// <summary>The error type GoCardless gives for a request that names something that does not exist.</summary>
    public const string InvalidApiUsage = "invalid_api_usage";

    /// <summary>The error reason GoCardless gives for a resource that does not exist.</summary>
    public const string ResourceNotFound = "resource_not_found";

    /// <summary>
    /// The error reason GoCardless gives when a call repeats an idempotency key that an earlier call already used to
    /// create a resource, and the reply names that resource.
    /// </summary>
    public const string IdempotentCreationConflict = "idempotent_creation_conflict";

    /// <summary>The error type GoCardless gives when a resource is not in a state the call can act on.</summary>
    public const string InvalidState = "invalid_state";

    /// <summary>The error reason GoCardless gives when a resource can no longer be cancelled.</summary>
    public const string CancellationFailed = "cancellation_failed";

    /// <summary>The longest error code in characters that is accepted.</summary>
    private const int MaxLength = 64;

    /// <summary>
    /// Accepts a code only when it is 1 to 64 characters of lower case Latin letters, digits and underscores, the shape
    /// of every code GoCardless documents.
    /// </summary>
    /// <param name="code">The code as GoCardless sent it; may be <see langword="null"/>.</param>
    /// <returns>The code itself when it has that shape, otherwise <see langword="null"/>.</returns>
    public static string? Accept(string? code)
    {
        if (string.IsNullOrEmpty(code) || code.Length > MaxLength)
        {
            return null;
        }

        return code.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_') ? code : null;
    }
}
