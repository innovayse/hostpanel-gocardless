namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>A refund as the plugin understands it, free of any wire format.</summary>
/// <param name="Id">The refund id, beginning with <c>RF</c>; the reference this plugin hands back to the host.</param>
/// <param name="Status">The refund status word exactly as GoCardless wrote it, for example <c>created</c>.</param>
/// <param name="HostRefundId">
/// The host refund id the plugin stored in the metadata of the refund, or <see langword="null"/> when there is none.
/// </param>
internal sealed record GoCardlessRefund(string? Id, string? Status, string? HostRefundId);
