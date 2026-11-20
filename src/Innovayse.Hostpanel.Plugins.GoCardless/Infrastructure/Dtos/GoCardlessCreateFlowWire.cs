using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Dtos;

/// <summary>The body of the create-flow call: the flow under its plural name.</summary>
/// <param name="BillingRequestFlows">The flow to create.</param>
internal sealed record GoCardlessCreateFlowWire(
    [property: JsonPropertyName(GoCardlessMembers.BillingRequestFlows)] GoCardlessNewFlowWire BillingRequestFlows)
{
    /// <summary>
    /// Builds the body of the hosted page flow of a billing request. The payer is sent back to the host's address when
    /// the flow ends and also when there is no way forward in it, whatever the outcome; the host reads the outcome
    /// from the status, not from the address.
    /// </summary>
    /// <param name="billingRequestId">The billing request id.</param>
    /// <param name="returnUrl">The address the payer is returned to.</param>
    /// <param name="prefill">
    /// What the page is prefilled with; a member the prefill does not carry is left out of the body.
    /// </param>
    /// <returns>The body.</returns>
    public static GoCardlessCreateFlowWire From(string billingRequestId, string returnUrl, GoCardlessPrefill prefill)
    {
        var customer = prefill.Email is null ? null : new GoCardlessPrefilledCustomerWire(prefill.Email);
        var flow = new GoCardlessNewFlowWire(
            returnUrl, returnUrl, new GoCardlessFlowLinksWire(billingRequestId), prefill.Language, customer);
        return new GoCardlessCreateFlowWire(flow);
    }
}
