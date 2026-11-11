using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>
/// The shape of access tokens: a sandbox token starts with <c>sandbox_</c>, a live token with <c>live_</c>.
/// </summary>
internal static class GoCardlessAccessTokens
{
    /// <summary>The prefix of a sandbox access token.</summary>
    private const string SandboxPrefix = "sandbox_";

    /// <summary>The prefix of a live access token.</summary>
    private const string LivePrefix = "live_";

    /// <summary>Gets the prefix a token of a mode starts with.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The prefix.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string Prefix(GoCardlessMode mode)
    {
        return mode switch
        {
            GoCardlessMode.Sandbox => SandboxPrefix,
            GoCardlessMode.Live => LivePrefix,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown GoCardless mode."),
        };
    }

    /// <summary>
    /// Tells whether a token belongs to a mode. A live token in sandbox mode, or the other way round, is a mistake that
    /// would send a test through a live account or real money through a payment meant as a test, so it is refused
    /// before any call is made to GoCardless.
    /// </summary>
    /// <param name="mode">The mode.</param>
    /// <param name="token">The access token; never written to a log or a message.</param>
    /// <returns>
    /// <see langword="true"/> when the token starts with the prefix of the mode and has something after it.
    /// </returns>
    public static bool Matches(GoCardlessMode mode, string token)
    {
        var prefix = Prefix(mode);
        return token.Length > prefix.Length && token.StartsWith(prefix, StringComparison.Ordinal);
    }
}
