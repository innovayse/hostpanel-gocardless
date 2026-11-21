using System.Text;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Domain;

/// <summary>The signature of a webhook delivery and the events that ask for an order read.</summary>
public sealed class GoCardlessWebhookSignatureTests
{
    /// <summary>The body the signatures below are made for.</summary>
    private const string Body = "{\"events\":[]}";

    /// <summary>The signature GoCardless would send is accepted, in lower or upper case hex.</summary>
    /// <param name="upper">Whether the hex is sent in upper case.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Matches_TheSignatureOfTheBody_IsAccepted(bool upper)
    {
        var signature = WebhookCalls.Sign(Body, WebhookCalls.Secret);

        Assert.True(GoCardlessWebhookSignature.Matches(
            Encoding.UTF8.GetBytes(Body), upper ? signature.ToUpperInvariant() : signature, WebhookCalls.Secret));
    }

    /// <summary>A missing, blank, short, other-secret or other-body signature is refused.</summary>
    /// <param name="signature">The signature header; <c>OTHER_SECRET</c> and <c>OTHER_BODY</c> stand for real ones.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abcd")]
    [InlineData("OTHER_SECRET")]
    [InlineData("OTHER_BODY")]
    public void Matches_AnyOtherSignature_IsRefused(string? signature)
    {
        var given = signature switch
        {
            "OTHER_SECRET" => WebhookCalls.Sign(Body, "another-secret"),
            "OTHER_BODY" => WebhookCalls.Sign("{}", WebhookCalls.Secret),
            _ => signature,
        };

        Assert.False(GoCardlessWebhookSignature.Matches(Encoding.UTF8.GetBytes(Body), given, WebhookCalls.Secret));
    }

    /// <summary>Only the end of a billing request that names it asks for a read.</summary>
    /// <param name="resource">The event resource.</param>
    /// <param name="action">The event action.</param>
    /// <param name="id">The billing request id.</param>
    /// <param name="expected">The order to read, or <see langword="null"/>.</param>
    [Theory]
    [InlineData(GoCardlessEventResource.BillingRequests, GoCardlessEventAction.Fulfilled, "BRQ1", "BRQ1")]
    [InlineData(GoCardlessEventResource.BillingRequests, GoCardlessEventAction.Cancelled, "BRQ1", "BRQ1")]
    [InlineData(GoCardlessEventResource.BillingRequests, GoCardlessEventAction.Failed, "BRQ1", "BRQ1")]
    [InlineData(GoCardlessEventResource.BillingRequests, GoCardlessEventAction.Unknown, "BRQ1", null)]
    [InlineData(GoCardlessEventResource.Unknown, GoCardlessEventAction.Fulfilled, "BRQ1", null)]
    [InlineData(GoCardlessEventResource.BillingRequests, GoCardlessEventAction.Fulfilled, null, null)]
    [InlineData(GoCardlessEventResource.BillingRequests, GoCardlessEventAction.Fulfilled, " ", null)]
    public void OrderToRead_Event_NamesTheOrderOnlyWhenABillingRequestEnds(
        GoCardlessEventResource resource, GoCardlessEventAction action, string? id, string? expected)
    {
        Assert.Equal(expected, new GoCardlessWebhookEvent(resource, action, id).OrderToRead);
    }
}
