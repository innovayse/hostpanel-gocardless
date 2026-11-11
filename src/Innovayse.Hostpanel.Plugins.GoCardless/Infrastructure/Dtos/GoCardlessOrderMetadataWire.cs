using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The metadata a billing request is created with.</summary>
/// <param name="OrderNumber">The host's order number.</param>
internal sealed record GoCardlessOrderMetadataWire(
    [property: JsonPropertyName(GoCardlessMembers.OrderNumber)] string OrderNumber);
