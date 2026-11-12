using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Domain;

/// <summary>Which hosted page addresses belong to which GoCardless environment.</summary>
public sealed class GoCardlessHostsTests
{
    /// <summary>
    /// Only an https address on exactly the hosted page host of the mode, on the default port and with no user
    /// information, is accepted; every other address is refused.
    /// </summary>
    /// <param name="sandbox">Whether the mode asked about is the sandbox; otherwise it is live.</param>
    /// <param name="url">The address.</param>
    /// <param name="expected">Whether the address is accepted.</param>
    [Theory]
    [InlineData(true, "https://pay-sandbox.gocardless.com/billing/static/flow?id=BRF1", true)]
    [InlineData(true, "https://PAY-SANDBOX.gocardless.com/billing/static/flow?id=BRF1", true)]
    [InlineData(true, "https://pay-sandbox.gocardless.com:443/billing/static/flow?id=BRF1", true)]
    [InlineData(true, "https://pay.gocardless.com/billing/static/flow?id=BRF1", false)]
    [InlineData(true, "http://pay-sandbox.gocardless.com/billing/static/flow?id=BRF1", false)]
    [InlineData(true, "https://pay-sandbox.gocardless.com:8443/billing/static/flow?id=BRF1", false)]
    [InlineData(true, "https://user@pay-sandbox.gocardless.com/billing/static/flow?id=BRF1", false)]
    [InlineData(true, "https://user:secret@pay-sandbox.gocardless.com/billing/static/flow?id=BRF1", false)]
    [InlineData(true, "https://pay-sandbox.gocardless.com.evil.example.test/flow", false)]
    [InlineData(true, "https://evil.example.test/pay-sandbox.gocardless.com", false)]
    [InlineData(true, "not a url", false)]
    [InlineData(true, "", false)]
    [InlineData(true, null, false)]
    [InlineData(false, "https://pay.gocardless.com/billing/static/flow?id=BRF1", true)]
    [InlineData(false, "https://pay.gocardless.com:8443/billing/static/flow?id=BRF1", false)]
    [InlineData(false, "https://user@pay.gocardless.com/billing/static/flow?id=BRF1", false)]
    [InlineData(false, "https://pay-sandbox.gocardless.com/billing/static/flow?id=BRF1", false)]
    [InlineData(false, "https://gocardless.com/flow", false)]
    [InlineData(false, "http://pay.gocardless.com/billing/static/flow?id=BRF1", false)]
    public void IsHostedPageUrl_Address_AcceptsOnlyTheHostedPageOfTheMode(bool sandbox, string? url, bool expected)
    {
        var mode = sandbox ? GoCardlessMode.Sandbox : GoCardlessMode.Live;

        Assert.Equal(expected, GoCardlessHosts.IsHostedPageUrl(mode, url));
    }

    /// <summary>A mode that is not defined has no hosted page host.</summary>
    [Fact]
    public void IsHostedPageUrl_UndefinedMode_Refuses()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => GoCardlessHosts.IsHostedPageUrl((GoCardlessMode)0, "https://pay.gocardless.com/flow"));
    }
}
