using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The paging information of a list answer.</summary>
/// <param name="Cursors">The cursors that point to the pages before and after this one.</param>
internal sealed record GoCardlessListMetaWire(
    [property: JsonPropertyName(GoCardlessMembers.Cursors)] GoCardlessCursorsWire? Cursors);
