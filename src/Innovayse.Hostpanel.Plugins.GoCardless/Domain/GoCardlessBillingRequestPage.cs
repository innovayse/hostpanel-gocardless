namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>One page of the billing requests of a customer, newest first.</summary>
/// <param name="BillingRequests">The billing requests of the page.</param>
/// <param name="After">The cursor of the next page, or <see langword="null"/> on the last page.</param>
internal sealed record GoCardlessBillingRequestPage(IReadOnlyList<GoCardlessBillingRequest> BillingRequests, string? After);
