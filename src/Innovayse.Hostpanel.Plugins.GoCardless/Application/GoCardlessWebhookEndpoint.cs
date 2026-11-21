using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.GoCardless.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Application;

/// <summary>
/// Answers the webhook GoCardless calls when a billing request ends. A delivery is a hint, never proof: the endpoint
/// marks nothing paid, it only asks the host to read the order from GoCardless now (the host then calls the status read
/// of the plugin), so a payer who finished is seen at once instead of at the next scheduled read. A delivery is accepted
/// only when its signature matches the secret of the endpoint; every other delivery is refused before its body is read.
/// </summary>
internal sealed class GoCardlessWebhookEndpoint
{
    /// <summary>The media type of the plain sentence an answer carries.</summary>
    private const string TextContentType = "text/plain; charset=utf-8";

    /// <summary>The status GoCardless documents for a signature that does not match; it is not retried.</summary>
    private const int InvalidSignatureStatus = 498;

    /// <summary>The status that is answered when the delivery cannot be accepted yet and GoCardless should retry.</summary>
    private const int UnavailableStatus = 503;

    /// <summary>The status of a delivery whose body is not a webhook body.</summary>
    private const int BadRequestStatus = 400;

    /// <summary>The status of an accepted delivery.</summary>
    private const int AcceptedStatus = 200;

    /// <summary>Reads the body of a delivery.</summary>
    private readonly IGoCardlessWebhookReader _reader;

    /// <summary>The secret of the webhook endpoint of the configured mode, or <see langword="null"/> when none is set.</summary>
    private readonly string? _secret;

    /// <summary>Structured logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the endpoint.</summary>
    /// <param name="reader">Reads the body of a delivery.</param>
    /// <param name="secret">
    /// The secret of the webhook endpoint of the configured mode, or <see langword="null"/> when none is set.
    /// </param>
    /// <param name="logger">Structured logger.</param>
    public GoCardlessWebhookEndpoint(IGoCardlessWebhookReader reader, string? secret, ILogger logger)
    {
        _reader = reader;
        _secret = secret;
        _logger = logger;
    }

    /// <summary>Answers one delivery.</summary>
    /// <param name="call">The callback the host forwarded.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 for an accepted delivery, whether or not it asked for a read, 400 for a body that is not a delivery, 498 for
    /// a signature that does not match, and 503 while no webhook secret is saved.
    /// </returns>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(_secret))
        {
            // Nothing can be verified, so nothing is accepted; 503 makes GoCardless deliver again once the secret is saved.
            _logger.LogWarning("A GoCardless webhook arrived but no webhook secret is set for the configured mode");
            return Answer(UnavailableStatus, "The webhook secret is not set.");
        }

        if (!GoCardlessWebhookSignature.Matches(call.Body.Span, SignatureOf(call), _secret))
        {
            _logger.LogWarning("A GoCardless webhook arrived with a signature that does not match, so it was refused");
            return Answer(InvalidSignatureStatus, "The signature does not match.");
        }

        var events = _reader.Read(call.Body.Span);
        if (events is null)
        {
            return Answer(BadRequestStatus, "The body is not a webhook delivery.");
        }

        var orders = events.Select(e => e.OrderToRead).OfType<string>().Distinct(StringComparer.Ordinal).ToList();
        if (orders.Count > 0)
        {
            await RequestReadsAsync(call.Host, orders, ct);
        }

        return Answer(AcceptedStatus, "Accepted.");
    }

    /// <summary>Asks the host to read each order, when the host can.</summary>
    /// <param name="host">The host API of the call.</param>
    /// <param name="orders">The gateway order ids to read, each once.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the host has taken every request.</returns>
    private async Task RequestReadsAsync(IPluginHostApi host, IReadOnlyList<string> orders, CancellationToken ct)
    {
        if (host is not IPluginHostPaymentApi paymentHost)
        {
            // A host without the capability still reads pending orders on its own schedule, so the delivery is accepted.
            _logger.LogWarning("The host cannot be asked to read an order, so {Count} order read(s) were skipped", orders.Count);
            return;
        }

        foreach (var order in orders)
        {
            await paymentHost.RequestOrderReadAsync(order, ct);
        }
    }

    /// <summary>Finds the signature header of a delivery, whatever the case of its name.</summary>
    /// <param name="call">The callback.</param>
    /// <returns>The first value of the header, or <see langword="null"/> when there is none.</returns>
    private static string? SignatureOf(PluginCall call)
    {
        return call.Headers
            .FirstOrDefault(h => string.Equals(h.Key, GoCardlessWebhookSignature.HeaderName, StringComparison.OrdinalIgnoreCase))
            .Value?.FirstOrDefault();
    }

    /// <summary>Builds the plain text answer GoCardless reads the status of.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="sentence">A short sentence for whoever reads the delivery log.</param>
    /// <returns>The reply.</returns>
    private static PluginReply Answer(int status, string sentence)
    {
        return PluginReply.Raw(status, Encoding.UTF8.GetBytes(sentence), TextContentType);
    }
}
