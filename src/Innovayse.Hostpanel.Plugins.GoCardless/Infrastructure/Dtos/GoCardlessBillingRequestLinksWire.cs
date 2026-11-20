using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The links of a billing request; only the payment and the mandate are read.</summary>
/// <param name="PaymentRequestPayment">
/// The id of the payment created from the payment request, present once the billing request is fulfilled.
/// </param>
/// <param name="MandateRequestMandate">
/// The id of the mandate created from the mandate request, present once the billing request is fulfilled and only when
/// it asked for a mandate.
/// </param>
internal sealed record GoCardlessBillingRequestLinksWire(
    [property: JsonPropertyName(GoCardlessMembers.PaymentRequestPayment)] string? PaymentRequestPayment,
    [property: JsonPropertyName(GoCardlessMembers.MandateRequestMandate)] string? MandateRequestMandate = null);
