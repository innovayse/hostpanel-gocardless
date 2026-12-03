using System.Security.Cryptography;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

/// <summary>Builds the webhook deliveries the tests send to the plugin.</summary>
internal static class WebhookCalls
{
    /// <summary>The webhook secret the tests configure and sign with.</summary>
    public const string Secret = "synthetic-webhook-secret";

    /// <summary>A delivery with one billing request event.</summary>
    /// <param name="action">The event action.</param>
    /// <param name="billingRequestId">The billing request id the event links to.</param>
    /// <returns>The body text.</returns>
    public static string BillingRequestEvent(string action, string billingRequestId)
    {
        return "{\"events\":[{\"id\":\"EV1\",\"resource_type\":\"billing_requests\",\"action\":\"" + action
            + "\",\"links\":{\"billing_request\":\"" + billingRequestId + "\"}}]}";
    }

    /// <summary>A delivery with one payment event, which links only the payment, as GoCardless documents it.</summary>
    /// <param name="action">The event action, for example <c>charged_back</c>.</param>
    /// <param name="paymentId">The payment id the event links to.</param>
    /// <returns>The body text.</returns>
    public static string PaymentEvent(string action, string paymentId)
    {
        return "{\"events\":[{\"id\":\"EV2\",\"resource_type\":\"payments\",\"action\":\"" + action
            + "\",\"links\":{\"payment\":\"" + paymentId + "\",\"parent_event\":\"EV1\"}}]}";
    }

    /// <summary>Signs a body the way GoCardless does.</summary>
    /// <param name="body">The body text.</param>
    /// <param name="secret">The secret to sign with.</param>
    /// <returns>The lower case hex of the HMAC-SHA256 of the body.</returns>
    public static string Sign(string body, string secret)
    {
        return Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body)))
            .ToLowerInvariant();
    }

    /// <summary>Builds the callback the host would forward.</summary>
    /// <param name="body">The body text.</param>
    /// <param name="signature">The signature header value, or <see langword="null"/> for none.</param>
    /// <param name="host">The host API of the call.</param>
    /// <returns>The call.</returns>
    public static PluginCall Call(string body, string? signature, IPluginHostApi host)
    {
        var headers = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (signature is not null)
        {
            // A lower case name: the plugin must find the header whatever the host's case.
            headers[GoCardlessWebhookSignature.HeaderName.ToLowerInvariant()] = [signature];
        }

        return new PluginCall
        {
            Area = PluginArea.Callback,
            Method = PluginRouteMethod.Post,
            Route = "/webhook",
            Language = "en",
            Caller = new PluginCaller { UserRef = "callback" },
            Host = host,
            Store = new InMemoryPluginStore(),
            Headers = headers,
            Body = Encoding.UTF8.GetBytes(body),
            ContentType = "application/json",
        };
    }
}
