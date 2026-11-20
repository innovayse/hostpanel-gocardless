using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Application;

/// <summary>
/// Words the result of the connection read as the report the host shows next to Test Connection. Every sentence is fixed:
/// it never carries a token, a response body or the words of an exception.
/// </summary>
internal static class GoCardlessConnectionReports
{
    /// <summary>The sentence for a connection that works.</summary>
    public const string ConnectedDetail = "GoCardless accepted the access token.";

    /// <summary>The sentence for an access token GoCardless refuses.</summary>
    public const string RefusedDetail = "GoCardless refused the access token. Check the token and the mode.";

    /// <summary>The sentence for a rate limited call.</summary>
    public const string RateLimitedDetail = "GoCardless is limiting the calls. Try again in a moment.";

    /// <summary>The sentence for GoCardless that could not be reached or failed.</summary>
    public const string UnavailableDetail = "GoCardless could not be reached or answered with an error.";

    /// <summary>The sentence for settings that are not complete, so no call was made.</summary>
    public const string NotConfiguredDetail = "The settings are not complete: check the mode and its access token.";

    /// <summary>Gets the report for a settings problem found before any call was made.</summary>
    public static PluginStatusReport NotConfigured { get; } =
        new(PluginHealth.Unavailable, NotConfiguredDetail);

    /// <summary>Words the result of the connection read.</summary>
    /// <param name="state">How the read ended.</param>
    /// <returns>Healthy for a connected token, degraded for a rate limit, otherwise unavailable.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="state"/> is not a defined state.</exception>
    public static PluginStatusReport From(GoCardlessConnectionState state)
    {
        return state switch
        {
            GoCardlessConnectionState.Connected => new PluginStatusReport(PluginHealth.Healthy, ConnectedDetail),
            GoCardlessConnectionState.Refused => new PluginStatusReport(PluginHealth.Unavailable, RefusedDetail),
            GoCardlessConnectionState.RateLimited => new PluginStatusReport(PluginHealth.Degraded, RateLimitedDetail),
            GoCardlessConnectionState.Unavailable => new PluginStatusReport(PluginHealth.Unavailable, UnavailableDetail),
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown connection state."),
        };
    }
}
