using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>
/// The plugin refused to act on an answer GoCardless gave, because acting on it would send the payer to an address that
/// is not GoCardless's or report money as moved that did not move. It is the plugin's own decision, not a failure of
/// the call, so it lives beside the rules and not with the HTTP client. The message names the reason and nothing else.
/// </summary>
internal sealed class GoCardlessRejectedException : Exception
{
    /// <summary>Initializes the exception.</summary>
    /// <param name="rejection">Why the plugin refused the answer.</param>
    public GoCardlessRejectedException(GoCardlessRejection rejection)
        : base($"GoCardless answer refused: {rejection}.")
    {
        Rejection = rejection;
    }

    /// <summary>Gets why the plugin refused the answer.</summary>
    public GoCardlessRejection Rejection { get; }
}
