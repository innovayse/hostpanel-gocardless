namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>One page of the refunds of a payment.</summary>
/// <param name="Refunds">The refunds of the page.</param>
/// <param name="HasMore">Whether GoCardless says there are more refunds than the page holds.</param>
internal sealed record GoCardlessRefundPage(IReadOnlyList<GoCardlessRefund> Refunds, bool HasMore);
