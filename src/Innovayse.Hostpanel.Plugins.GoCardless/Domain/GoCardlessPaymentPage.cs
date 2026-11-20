namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>One page of the payments of a customer, newest first.</summary>
/// <param name="Payments">The payments of the page.</param>
/// <param name="After">The cursor of the next page, or <see langword="null"/> on the last page.</param>
internal sealed record GoCardlessPaymentPage(IReadOnlyList<GoCardlessPayment> Payments, string? After);
