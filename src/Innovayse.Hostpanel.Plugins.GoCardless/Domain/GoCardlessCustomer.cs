namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>A customer as the plugin understands it, free of any wire format.</summary>
/// <param name="Id">The customer id, beginning with <c>CU</c>.</param>
/// <param name="DefaultMandateId">
/// The id of the mandate the host made the default method, kept in the customer's metadata, or <see langword="null"/>
/// when none was chosen.
/// </param>
internal sealed record GoCardlessCustomer(string? Id, string? DefaultMandateId);
