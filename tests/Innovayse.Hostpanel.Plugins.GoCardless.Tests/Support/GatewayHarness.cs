using Innovayse.Hostpanel.Plugins.GoCardless.Application;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

/// <summary>A gateway wired to the fake GoCardless with sandbox-mode settings, ready for one test.</summary>
internal sealed class GatewayHarness : IDisposable
{
    /// <summary>The sandbox access token every harness is configured with; tests assert it never leaks.</summary>
    public const string SandboxToken = "sandbox_SyntheticTokenValue123";

    /// <summary>The live access token every harness is configured with; tests assert it never leaks.</summary>
    public const string LiveToken = "live_SyntheticTokenValue456";

    /// <summary>
    /// The HTTP client the gateway sends through; it owns the fake handler and is disposed with the harness.
    /// </summary>
    private readonly HttpClient _http;

    /// <summary>Initializes the harness.</summary>
    /// <param name="overrides">Settings to replace; a <see langword="null"/> value removes the setting.</param>
    /// <param name="time">The clock the request timeouts run on; the system clock when omitted.</param>
    public GatewayHarness(IReadOnlyDictionary<string, string?>? overrides = null, TimeProvider? time = null)
    {
        var settings = new Dictionary<string, string?>
        {
            [Key(GoCardlessConfigKeys.SandboxAccessToken)] = SandboxToken,
            [Key(GoCardlessConfigKeys.LiveAccessToken)] = LiveToken,
            [Key(GoCardlessConfigKeys.Mode)] = "sandbox",
            [Key(GoCardlessConfigKeys.Currency)] = "EUR",
            [Key(GoCardlessConfigKeys.BankDebitFallback)] = "true",
        };
        foreach (var (name, value) in overrides ?? new Dictionary<string, string?>())
        {
            settings[Key(name)] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        _http = new HttpClient(Handler);
        Factory = new FakeHttpClientFactory(_http);
        Gateway = new GoCardlessPaymentGateway(configuration, Logger, Factory, time ?? TimeProvider.System);
    }

    /// <summary>Gets the fake GoCardless the gateway talks to.</summary>
    public FakeHttpMessageHandler Handler { get; } = new();

    /// <summary>Gets the logger that keeps every line the gateway writes.</summary>
    public RecordingLogger<GoCardlessPaymentGateway> Logger { get; } = new();

    /// <summary>
    /// Gets the client factory the gateway was built with, which remembers the names it was asked for.
    /// </summary>
    public FakeHttpClientFactory Factory { get; }

    /// <summary>Gets the gateway under test.</summary>
    public GoCardlessPaymentGateway Gateway { get; }

    /// <summary>Disposes the HTTP client, and with it the fake handler.</summary>
    public void Dispose()
    {
        _http.Dispose();
    }

    /// <summary>Builds the full configuration key of a setting, the way the SDK base class reads it.</summary>
    /// <param name="name">The setting key.</param>
    /// <returns>The key.</returns>
    private static string Key(string name)
    {
        return $"integration:{GoCardlessPaymentGateway.PluginId}:{name}";
    }
}
