namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions.Enums;

/// <summary>
/// Why a call to GoCardless failed, so a caller and a test can tell the failures apart without reading a message.
/// Values start at 1 and a number is never reused for another kind; 5 and 6 are retired, because the plugin's own
/// refusals moved out of the HTTP client.
/// </summary>
internal enum GoCardlessFailureKind
{
    /// <summary>
    /// GoCardless refused the call with a failure status other than 429 and 5xx, and an error of its own.
    /// </summary>
    VendorError = 1,

    /// <summary>
    /// GoCardless answered, but the body is not the JSON the call promises or is longer than the client reads.
    /// </summary>
    UnreadableBody = 2,

    /// <summary>GoCardless did not answer in time.</summary>
    Timeout = 3,

    /// <summary>GoCardless could not be reached.</summary>
    Transport = 4,

    /// <summary>The answer came from another address than the one that was called, as after a redirect.</summary>
    RedirectedAway = 7,

    /// <summary>GoCardless answered HTTP 429: too many calls, so the same call may succeed later.</summary>
    RateLimited = 8,

    /// <summary>
    /// GoCardless answered with a 5xx status: it failed on its side, so the same call may succeed later.
    /// </summary>
    ServerError = 9,
}
