using System.Diagnostics.CodeAnalysis;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>
/// Recognises the hosted page addresses of one GoCardless environment, so a plugin never redirects a payer to a foreign
/// host or to the other environment.
/// </summary>
internal static class GoCardlessHosts
{
    /// <summary>The host of the hosted pages of the live environment.</summary>
    private const string LiveHostedPageHost = "pay.gocardless.com";

    /// <summary>The host of the hosted pages of the sandbox.</summary>
    private const string SandboxHostedPageHost = "pay-sandbox.gocardless.com";

    /// <summary>
    /// Tells whether an address is an <c>https</c> URL on the hosted page host of the mode, and on
    /// no other host. It must use the default https port and carry no user information, so it cannot
    /// reach another service on the same host or hide the real host behind a name.
    /// </summary>
    /// <param name="mode">The mode whose hosted page host is expected.</param>
    /// <param name="url">The address to check; may be <see langword="null"/>.</param>
    /// <returns>
    /// <see langword="true"/> when it is an https address on exactly the hosted page host of the mode, on the default
    /// port and with no user information.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static bool IsHostedPageUrl(GoCardlessMode mode, [NotNullWhen(true)] string? url)
    {
        var host = mode switch
        {
            GoCardlessMode.Sandbox => SandboxHostedPageHost,
            GoCardlessMode.Live => LiveHostedPageHost,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown GoCardless mode."),
        };
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.IsDefaultPort
            && uri.UserInfo.Length == 0
            && uri.Host.Equals(host, StringComparison.OrdinalIgnoreCase);
    }
}
