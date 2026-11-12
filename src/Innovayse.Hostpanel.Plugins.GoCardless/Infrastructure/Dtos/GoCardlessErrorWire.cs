using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The body of a failed call: GoCardless wraps the error under <c>error</c>.</summary>
/// <param name="Error">The error.</param>
internal sealed record GoCardlessErrorWire(
    [property: JsonPropertyName(GoCardlessMembers.Error)] GoCardlessErrorBodyWire? Error);
