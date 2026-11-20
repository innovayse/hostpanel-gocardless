using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>
/// A billing request as it is sent on create. A member that is not set is left out of the body, so a payment that saves
/// no method sends exactly what it always did.
/// </summary>
/// <param name="PaymentRequest">
/// The one payment request, which the payer completes on the hosted pages; <see langword="null"/> for a billing request
/// that only sets up a mandate.
/// </param>
/// <param name="FallbackEnabled">
/// Whether a payer whose bank cannot pay instantly may fall back to a bank debit; <see langword="null"/> when there is
/// no payment request.
/// </param>
/// <param name="Metadata">The metadata that ties the billing request to the host's order, or <see langword="null"/>.</param>
/// <param name="MandateRequest">The mandate to set up, or <see langword="null"/> when none is wanted.</param>
/// <param name="Links">The customer the mandate is saved for, or <see langword="null"/> when none is named.</param>
internal sealed record GoCardlessNewBillingRequestWire(
    [property: JsonPropertyName(GoCardlessMembers.PaymentRequest)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    GoCardlessPaymentRequestWire? PaymentRequest,
    [property: JsonPropertyName(GoCardlessMembers.FallbackEnabled)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    bool? FallbackEnabled,
    [property: JsonPropertyName(GoCardlessMembers.Metadata)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    GoCardlessOrderMetadataWire? Metadata,
    [property: JsonPropertyName(GoCardlessMembers.MandateRequest)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    GoCardlessMandateRequestWire? MandateRequest = null,
    [property: JsonPropertyName(GoCardlessMembers.Links)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    GoCardlessBillingRequestCustomerLinksWire? Links = null);
