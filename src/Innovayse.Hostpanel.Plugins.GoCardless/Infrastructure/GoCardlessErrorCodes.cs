namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure;

/// <summary>
/// Checks the error codes GoCardless sends before they enter a message or a log line, so a body that carries free text,
/// a line break or a credential in a code field is never repeated.
/// </summary>
internal static class GoCardlessErrorCodes
{
    /// <summary>The longest error code in characters that is accepted.</summary>
    private const int MaxLength = 64;

    /// <summary>
    /// Accepts a code only when it is 1 to 64 characters of lower case Latin letters,
    /// digits and underscores, the shape of every code GoCardless documents.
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
