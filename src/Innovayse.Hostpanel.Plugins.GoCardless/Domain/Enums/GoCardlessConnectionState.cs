namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

/// <summary>
/// How a cheap authenticated read of GoCardless ended, which is all the connection test needs to know. Values start at 1.
/// </summary>
internal enum GoCardlessConnectionState
{
    /// <summary>GoCardless answered and accepted the access token.</summary>
    Connected = 1,

    /// <summary>GoCardless refused the access token, or the account may not read what was asked.</summary>
    Refused = 2,

    /// <summary>GoCardless answered that too many calls were made, so the same call may succeed later.</summary>
    RateLimited = 3,

    /// <summary>GoCardless could not be reached, failed on its side or answered something unreadable.</summary>
    Unavailable = 4,
}
