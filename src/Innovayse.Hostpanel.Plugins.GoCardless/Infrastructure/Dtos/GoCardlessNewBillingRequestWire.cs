using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>A billing request as it is sent on create.</summary>
/// <param name="PaymentRequest">The one payment request, which the payer completes on the hosted pages.</param>
/// <param name="FallbackEnabled">Whether a payer whose bank cannot pay instantly may fall back to a bank debit.</param>
/// <param name="Metadata">The metadata that ties the billing request to the host's order.</param>
internal sealed record GoCardlessNewBillingRequestWire(
    [property: JsonPropertyName(GoCardlessMembers.PaymentRequest)] GoCardlessPaymentRequestWire PaymentRequest,
    [property: JsonPropertyName(GoCardlessMembers.FallbackEnabled)] bool FallbackEnabled,
    [property: JsonPropertyName(GoCardlessMembers.Metadata)] GoCardlessOrderMetadataWire Metadata);
