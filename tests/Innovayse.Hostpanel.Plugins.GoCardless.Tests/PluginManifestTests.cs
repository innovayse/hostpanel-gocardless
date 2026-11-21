using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.GoCardless.Application;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests;

/// <summary>The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.</summary>
public sealed class PluginManifestTests
{
    /// <summary>
    /// Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.
    /// </summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Loads the manifest copied next to the test assembly.</summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Load()
    {
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json"));
        return JsonSerializer.Deserialize<PluginManifest>(text, Options)
            ?? throw new InvalidOperationException("plugin.json did not read as a manifest.");
    }

    /// <summary>
    /// The manifest declares version 2, a payment plugin, and the id the code reads its settings under.
    /// </summary>
    [Fact]
    public void Manifest_Declaration_IsAV2PaymentPlugin()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Payment, manifest.Type);
        Assert.Equal(GoCardlessPaymentGateway.PluginId, manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The manifest declares the stored credentials and endpoints capabilities and nothing else, and the gateway
    /// implements the interfaces the capabilities promise, the cancel contract and the status report. Its one route is
    /// the public webhook callback, a POST, and it has no client or admin routes and no external origins: the webhook
    /// only asks the host to read an order, settlement stays the host's reading of the status.
    /// </summary>
    [Fact]
    public void Manifest_Capabilities_AreStoredCredentialsAndEndpointsAndTheGatewayKeepsThePromise()
    {
        var manifest = Load();

        Assert.Equal(
            new[] { PluginCapabilities.StoredCredentials, PluginCapabilities.Endpoints },
            manifest.Capabilities.ToArray());
        Assert.True(typeof(IStoredCredentialPlugin).IsAssignableFrom(typeof(GoCardlessPaymentGateway)));
        Assert.True(typeof(IPaymentCancelPlugin).IsAssignableFrom(typeof(GoCardlessPaymentGateway)));
        Assert.True(typeof(IPluginStatus).IsAssignableFrom(typeof(GoCardlessPaymentGateway)));
        var callback = Assert.Single(manifest.Api.Callbacks);
        Assert.Equal(PluginRouteMethod.Post, callback.Method);
        Assert.Equal("/webhook", callback.Path);
        Assert.Null(callback.Permission);
        Assert.Empty(manifest.Api.CallbackProblems());
        Assert.Empty(manifest.Api.Client);
        Assert.Empty(manifest.Api.Admin);
        Assert.Empty(manifest.ExternalOrigins);
        Assert.True(typeof(IPluginEndpoints).IsAssignableFrom(typeof(GoCardlessPaymentGateway)));
    }

    /// <summary>The plugin compiles against the SDK major the host requires.</summary>
    [Fact]
    public void Plugin_Assembly_ReferencesSdkThree()
    {
        var sdk = typeof(GoCardlessPaymentGateway).Assembly.GetReferencedAssemblies().Single(
            name => name.Name == "Hostpanel.Sdk");

        Assert.NotNull(sdk.Version);
        Assert.Equal(3, sdk.Version.Major);
    }

    /// <summary>The entry point names the gateway class, and that class implements the payment contract.</summary>
    [Fact]
    public void Manifest_EntryPoint_IsThePaymentGateway()
    {
        var manifest = Load();

        var type = typeof(GoCardlessPaymentGateway).Assembly.GetType(manifest.EntryPoint);

        Assert.Equal(typeof(GoCardlessPaymentGateway), type);
        Assert.True(typeof(IPaymentPlugin).IsAssignableFrom(type));
    }

    /// <summary>The manifest version equals the assembly version, so a release cannot ship a stale manifest.</summary>
    [Fact]
    public void Manifest_Version_MatchesTheAssembly()
    {
        var assemblyVersion = typeof(GoCardlessPaymentGateway).Assembly.GetName().Version;

        Assert.NotNull(assemblyVersion);
        Assert.Equal(
            Version.Parse(Load().Version),
            new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>
    /// The settings are typed: both tokens and both webhook secrets are secrets, the mode and the currency are selects
    /// and the fallback is a boolean that defaults to on, so a fresh install has the fallback enabled.
    /// </summary>
    [Fact]
    public void Manifest_Settings_AreTyped()
    {
        var settings = Load().GetSettings().ToDictionary(s => s.Key);

        Assert.Equal(PluginSettingType.Secret, settings[GoCardlessConfigKeys.SandboxAccessToken].Type);
        Assert.False(settings[GoCardlessConfigKeys.SandboxAccessToken].Required);
        Assert.Equal(PluginSettingType.Secret, settings[GoCardlessConfigKeys.LiveAccessToken].Type);
        Assert.False(settings[GoCardlessConfigKeys.LiveAccessToken].Required);
        Assert.Equal(PluginSettingType.Secret, settings[GoCardlessConfigKeys.SandboxWebhookSecret].Type);
        Assert.False(settings[GoCardlessConfigKeys.SandboxWebhookSecret].Required);
        Assert.Equal(PluginSettingType.Secret, settings[GoCardlessConfigKeys.LiveWebhookSecret].Type);
        Assert.False(settings[GoCardlessConfigKeys.LiveWebhookSecret].Required);

        var mode = settings[GoCardlessConfigKeys.Mode];
        Assert.Equal(PluginSettingType.Select, mode.Type);
        Assert.True(mode.Required);
        Assert.Equal(new[] { "sandbox", "live" }, mode.Options.Select(o => o.Value).ToArray());
        Assert.Equal("sandbox", mode.Default);

        Assert.Equal(PluginSettingType.Select, settings[GoCardlessConfigKeys.Currency].Type);

        var fallback = settings[GoCardlessConfigKeys.BankDebitFallback];
        Assert.Equal(PluginSettingType.Boolean, fallback.Type);
        Assert.Equal("true", fallback.Default);
    }

    /// <summary>Every setting key the code reads is declared, and nothing is declared that the code ignores.</summary>
    [Fact]
    public void Manifest_SettingKeys_AreExactlyTheOnesTheCodeReads()
    {
        var declared = Load().GetSettings().Select(s => s.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        var read = new[]
        {
            GoCardlessConfigKeys.SandboxAccessToken,
            GoCardlessConfigKeys.LiveAccessToken,
            GoCardlessConfigKeys.SandboxWebhookSecret,
            GoCardlessConfigKeys.LiveWebhookSecret,
            GoCardlessConfigKeys.Mode,
            GoCardlessConfigKeys.Currency,
            GoCardlessConfigKeys.BankDebitFallback,
        }.OrderBy(k => k, StringComparer.Ordinal).ToArray();

        Assert.Equal(read, declared);
    }

    /// <summary>
    /// Every currency the select offers is one the code can charge in, none is offered twice, and the default is one of
    /// them, so the select never offers a currency that is refused.
    /// </summary>
    [Fact]
    public void Manifest_Currencies_AreOnesTheCodeCanCharge()
    {
        var currency = Load().GetSettings().Single(s => s.Key == GoCardlessConfigKeys.Currency);
        var offered = currency.Options.Select(o => o.Value).ToList();

        Assert.Equal(offered.Count, offered.Distinct().Count());
        Assert.All(offered, alpha => Assert.NotNull(GoCardlessCurrencies.FromAlpha(alpha)));
        Assert.Contains(currency.Default, offered);
    }

    /// <summary>The select defaults are real options.</summary>
    [Fact]
    public void Manifest_SelectDefaults_AreOptions()
    {
        foreach (var setting in Load().GetSettings().Where(s => s.Type == PluginSettingType.Select))
        {
            Assert.Contains(setting.Default, setting.Options.Select(o => o.Value));
        }
    }

    /// <summary>English, Russian and Armenian define the same keys, none of them empty.</summary>
    [Fact]
    public void Manifest_Locales_DefineTheSameKeys()
    {
        var locales = Load().Locales;

        Assert.Equal(new[] { "en", "hy", "ru" }, locales.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
        foreach (var (name, texts) in locales)
        {
            Assert.Equal(
                locales["en"].Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray(),
                texts.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
            Assert.All(
                texts.Values,
                text => Assert.False(string.IsNullOrWhiteSpace(text), $"A text of locale {name} is empty."));
        }
    }

    /// <summary>Every label and description of a setting is a text key that exists in the English locale.</summary>
    [Fact]
    public void Manifest_SettingTexts_AreKeysOfTheEnglishLocale()
    {
        var manifest = Load();

        foreach (var setting in manifest.GetSettings())
        {
            Assert.Contains(setting.Label, manifest.Locales["en"].Keys);
            Assert.NotNull(setting.Description);
            Assert.Contains(setting.Description, manifest.Locales["en"].Keys);
        }
    }

    /// <summary>
    /// The manifest names an icon inside the package, a hex colour for the fallback block, and the icon file ships and
    /// is a plain SVG: an <c>svg</c> root, no script, no event handler and no reference outside the document.
    /// </summary>
    [Fact]
    public void Manifest_Icon_IsAPlainSvgInsideThePackage()
    {
        using var manifest = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json")));
        var icon = manifest.RootElement.GetProperty("icon").GetString() ?? string.Empty;

        Assert.Equal("assets/icon.svg", icon);
        Assert.Matches("^#[0-9a-fA-F]{6}$", manifest.RootElement.GetProperty("color").GetString() ?? string.Empty);

        var path = Path.Combine(AppContext.BaseDirectory, icon);
        Assert.True(File.Exists(path), "The icon named by plugin.json must ship beside the manifest.");

        // XDocument.Load refuses a DTD by default, so an entity cannot pull in anything external.
        var root = XDocument.Load(path).Root;
        Assert.NotNull(root);
        Assert.Equal("svg", root.Name.LocalName);
        Assert.Equal("http://www.w3.org/2000/svg", root.Name.NamespaceName);

        var forbidden = new[]
        {
            "script", "foreignObject", "iframe", "object", "embed", "image", "a", "animate", "set",
        };
        foreach (var element in root.DescendantsAndSelf())
        {
            Assert.DoesNotContain(element.Name.LocalName, forbidden);

            foreach (var attribute in element.Attributes())
            {
                Assert.False(
                    attribute.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase),
                    $"Event handler {attribute.Name.LocalName} is not allowed.");

                if (attribute.Name.LocalName.Equals("href", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.StartsWith("#", attribute.Value);
                }

                var isNamespaceDeclaration = attribute.Name.LocalName == "xmlns"
                    || attribute.Name.NamespaceName == "http://www.w3.org/2000/xmlns/";
                if (!isNamespaceDeclaration)
                {
                    Assert.DoesNotContain("javascript:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("http:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("https:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("data:", attribute.Value, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
    }
}
