using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>One error of a failed call; its free-text message is not read.</summary>
/// <param name="Reason">The error reason code, for example <c>idempotent_creation_conflict</c>.</param>
/// <param name="Links">
/// The resources the error links to; <c>conflicting_resource_id</c> names the resource of an idempotency conflict.
/// </param>
internal sealed record GoCardlessErrorItemWire(
    [property: JsonPropertyName(GoCardlessMembers.Reason)] string? Reason,
    [property: JsonPropertyName(GoCardlessMembers.Links)] Dictionary<string, string>? Links);
