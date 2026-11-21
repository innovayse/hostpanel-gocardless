namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

/// <summary>
/// What happened to a billing request, as far as this plugin acts on it: the actions that end it. Read with
/// <see cref="GoCardlessStatusWords.Parse(string, GoCardlessEventAction)"/>. Values start at 1.
/// </summary>
internal enum GoCardlessEventAction
{
    /// <summary>An action this plugin does not act on; the event is acknowledged and nothing else.</summary>
    Unknown = 1,

    /// <summary>The billing request was fulfilled: the payment exists.</summary>
    Fulfilled = 2,

    /// <summary>The billing request was cancelled.</summary>
    Cancelled = 3,

    /// <summary>The billing request failed.</summary>
    Failed = 4,
}
