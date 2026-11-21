namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Configuration;

/// <summary>The setting keys of this plugin, exactly as <c>plugin.json</c> declares them.</summary>
internal static class GoCardlessConfigKeys
{
    /// <summary>The GoCardless sandbox access token, used in sandbox mode; stored encrypted by the host.</summary>
    public const string SandboxAccessToken = "sandbox_access_token";

    /// <summary>The GoCardless live access token, used in live mode; stored encrypted by the host.</summary>
    public const string LiveAccessToken = "live_access_token";

    /// <summary>The secret of the sandbox webhook endpoint, used in sandbox mode; stored encrypted by the host.</summary>
    public const string SandboxWebhookSecret = "sandbox_webhook_secret";

    /// <summary>The secret of the live webhook endpoint, used in live mode; stored encrypted by the host.</summary>
    public const string LiveWebhookSecret = "live_webhook_secret";

    /// <summary>The mode, <c>sandbox</c> or <c>live</c>.</summary>
    public const string Mode = "mode";

    /// <summary>The alphabetic ISO 4217 currency the plugin charges in.</summary>
    public const string Currency = "currency";

    /// <summary>
    /// Whether a payer whose bank cannot do an instant bank payment may pay by bank debit instead, <c>true</c> or
    /// <c>false</c>.
    /// </summary>
    public const string BankDebitFallback = "bank_debit_fallback";
}
