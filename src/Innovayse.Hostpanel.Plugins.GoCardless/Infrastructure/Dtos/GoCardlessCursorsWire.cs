using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The cursors of a list answer; only the one that points forward is read.</summary>
/// <param name="After">The cursor of the next page, or <see langword="null"/> on the last page.</param>
internal sealed record GoCardlessCursorsWire([property: JsonPropertyName(GoCardlessMembers.After)] string? After);
