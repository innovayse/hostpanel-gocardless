using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Application.Interfaces;

/// <summary>
/// Reads the body of a GoCardless webhook delivery. The application layer depends on this port, never on the wire
/// format.
/// </summary>
internal interface IGoCardlessWebhookReader
{
    /// <summary>Reads the events of a delivery.</summary>
    /// <param name="body">The raw request body.</param>
    /// <returns>The events, or <see langword="null"/> when the body is not a delivery.</returns>
    IReadOnlyList<GoCardlessWebhookEvent>? Read(ReadOnlySpan<byte> body);
}
