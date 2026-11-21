using System.Text.Json;
using Innovayse.Hostpanel.Plugins.GoCardless.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure;

/// <summary>Reads the JSON body of a GoCardless webhook delivery into the plugin's own events.</summary>
internal sealed class GoCardlessWebhookReader : IGoCardlessWebhookReader
{
    /// <summary>The options a body is read with; the wire records name every member.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new();

    /// <inheritdoc/>
    public IReadOnlyList<GoCardlessWebhookEvent>? Read(ReadOnlySpan<byte> body)
    {
        try
        {
            var wire = JsonSerializer.Deserialize<GoCardlessWebhookWire>(body, JsonOptions);
            return wire?.Events?.OfType<GoCardlessEventWire>().Select(e => e.ToDomain()).ToList();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
