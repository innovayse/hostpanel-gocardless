using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>One event of a webhook delivery; only what decides whether a billing request is read is kept.</summary>
/// <param name="ResourceType">The kind of resource the event is about, for example <c>billing_requests</c>.</param>
/// <param name="Action">What happened to the resource, for example <c>fulfilled</c>.</param>
/// <param name="Links">The resources the event links to.</param>
internal sealed record GoCardlessEventWire(
    [property: JsonPropertyName(GoCardlessMembers.ResourceType)] string? ResourceType,
    [property: JsonPropertyName(GoCardlessMembers.Action)] string? Action,
    [property: JsonPropertyName(GoCardlessMembers.Links)] GoCardlessEventLinksWire? Links)
{
    /// <summary>Converts the wire event into the plugin's own event.</summary>
    /// <returns>The event.</returns>
    public GoCardlessWebhookEvent ToDomain()
    {
        return new GoCardlessWebhookEvent(
            GoCardlessStatusWords.Parse(ResourceType, GoCardlessEventResource.Unknown),
            GoCardlessStatusWords.Parse(Action, GoCardlessEventAction.Unknown),
            Links?.BillingRequest,
            Links?.Payment);
    }
}
