using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The body of a webhook delivery: the events that happened.</summary>
/// <param name="Events">The events; an entry that is not an object reads as <see langword="null"/>.</param>
internal sealed record GoCardlessWebhookWire(
    [property: JsonPropertyName(GoCardlessMembers.Events)] IReadOnlyList<GoCardlessEventWire?>? Events);
