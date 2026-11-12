using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The links of a billing request; only the payment is read.</summary>
/// <param name="PaymentRequestPayment">
/// The id of the payment created from the payment request, present once the billing request is fulfilled.
/// </param>
internal sealed record GoCardlessBillingRequestLinksWire(
    [property: JsonPropertyName(GoCardlessMembers.PaymentRequestPayment)] string? PaymentRequestPayment);
