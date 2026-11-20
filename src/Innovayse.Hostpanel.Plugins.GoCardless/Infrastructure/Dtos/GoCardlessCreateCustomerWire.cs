using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The body of the create-customer and update-customer calls: the customer under its plural name.</summary>
/// <param name="Customers">The customer to create or the fields to change.</param>
internal sealed record GoCardlessCreateCustomerWire(
    [property: JsonPropertyName(GoCardlessMembers.Customers)] GoCardlessNewCustomerWire Customers)
{
    /// <summary>
    /// Builds the body that creates the customer of a client. The host's client reference goes in the metadata, and the
    /// name is left to the hosted page, which asks the payer for it.
    /// </summary>
    /// <param name="clientReference">The host's reference for the client.</param>
    /// <param name="email">The client's e-mail address, or <see langword="null"/> when unknown.</param>
    /// <returns>The body.</returns>
    public static GoCardlessCreateCustomerWire From(string clientReference, string? email)
    {
        var address = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        var metadata = new Dictionary<string, string> { [GoCardlessMembers.ClientReference] = clientReference };
        return new GoCardlessCreateCustomerWire(new GoCardlessNewCustomerWire(address, metadata));
    }

    /// <summary>Builds the body that records which mandate is the customer's default method.</summary>
    /// <param name="mandateId">The mandate to make the default.</param>
    /// <returns>The body.</returns>
    public static GoCardlessCreateCustomerWire ForDefaultMandate(string mandateId)
    {
        var metadata = new Dictionary<string, string> { [GoCardlessMembers.DefaultMandate] = mandateId };
        return new GoCardlessCreateCustomerWire(new GoCardlessNewCustomerWire(null, metadata));
    }
}
