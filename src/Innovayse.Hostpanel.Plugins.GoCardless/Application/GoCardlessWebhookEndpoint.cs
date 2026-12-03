using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.GoCardless.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Application;

/// <summary>
/// Answers the webhook GoCardless calls when a billing request ends, or when a payment fails or is charged back (also
/// after it was confirmed). A delivery is a hint, never proof: the endpoint marks nothing paid or reversed, it only asks
/// the host to read the order from GoCardless now (the host then calls the status read of the plugin, which reports a
/// failed or charged back payment as reversed), so a payer who finished, or a payment taken back, is seen at once. A
/// payment event names only the payment, so its billing request is looked up at GoCardless first. A delivery is accepted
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

    /// <summary>Creates the GoCardless API client, only when a payment event needs a look-up.</summary>
    private readonly Func<IGoCardlessApi> _apiFactory;

    /// <summary>Initializes the endpoint.</summary>
    /// <param name="reader">Reads the body of a delivery.</param>
    /// <param name="secret">
    /// The secret of the webhook endpoint of the configured mode, or <see langword="null"/> when none is set.
    /// </param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="apiFactory">
    /// Creates the GoCardless API client of the configured mode, called only when a failed or charged back payment must be
    /// traced to its billing request.
    /// </param>
    public GoCardlessWebhookEndpoint(
        IGoCardlessWebhookReader reader, string? secret, ILogger logger, Func<IGoCardlessApi> apiFactory)
    {
        _reader = reader;
        _secret = secret;
        _logger = logger;
        _apiFactory = apiFactory;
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

        var orders = events.Select(e => e.OrderToRead).OfType<string>().ToList();
        var payments = events.Select(e => e.PaymentToCheck).OfType<string>().Distinct(StringComparer.Ordinal).ToList();
        if (payments.Count > 0 && call.Host is IPluginHostPaymentApi)
        {
            try
            {
                orders.AddRange(await FindOrdersAsync(payments, ct));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                // The orders of a failed or charged back payment could not be looked up now; 503 makes GoCardless deliver
                // the events again, so a reversal is not lost. A repeat read of an order is safe for the host.
                _logger.LogWarning(ex, "The order of a reversed GoCardless payment could not be looked up; GoCardless retries");
                return Answer(UnavailableStatus, "The payment could not be looked up yet.");
            }
        }

        orders = orders.Distinct(StringComparer.Ordinal).ToList();
        if (orders.Count > 0)
        {
            await RequestReadsAsync(call.Host, orders, ct);
        }

        return Answer(AcceptedStatus, "Accepted.");
    }

    /// <summary>Looks up the billing request of each payment that may have been taken back.</summary>
    /// <param name="payments">The payment ids, each once.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The billing request ids found; a payment from no billing request adds none.</returns>
    private async Task<IReadOnlyList<string>> FindOrdersAsync(IReadOnlyList<string> payments, CancellationToken ct)
    {
        var finder = new GoCardlessPaymentOrders(_apiFactory());
        var found = new List<string>();
        foreach (var payment in payments)
        {
            var order = await finder.FindOrderAsync(payment, ct);
            if (order is null)
            {
                _logger.LogInformation("A failed or charged back GoCardless payment belongs to no billing request; nothing to read");
                continue;
            }

            found.Add(order);
        }

        return found;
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
