using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>
/// The error of a failed call. GoCardless also writes free-text messages; they are deliberately not read, because they
/// can repeat what was sent to GoCardless, such as a name or an address.
/// </summary>
/// <param name="Type">The error type code, for example <c>invalid_state</c>.</param>
/// <param name="Errors">The individual errors; the first one is read.</param>
internal sealed record GoCardlessErrorBodyWire(
    [property: JsonPropertyName(GoCardlessMembers.Type)] string? Type,
    [property: JsonPropertyName(GoCardlessMembers.Errors)] List<GoCardlessErrorItemWire>? Errors);
