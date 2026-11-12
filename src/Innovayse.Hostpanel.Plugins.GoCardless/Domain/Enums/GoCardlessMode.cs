namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

/// <summary>
/// Which GoCardless environment the plugin talks to, the <c>mode</c> setting. The two environments have their own API
/// host, their own access tokens and their own hosted pages, so the mode decides all three at once. Values start at 1;
/// 0 is not a mode.
/// </summary>
internal enum GoCardlessMode
{
    /// <summary>The sandbox: payments are simulated and no real money moves.</summary>
    Sandbox = 1,

    /// <summary>The live environment: payments are real and money moves.</summary>
    Live = 2,
}
