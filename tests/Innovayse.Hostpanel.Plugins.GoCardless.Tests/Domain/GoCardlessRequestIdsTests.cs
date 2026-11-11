using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Domain;

/// <summary>The idempotency keys: stable for a retry, different for anything that differs.</summary>
public sealed class GoCardlessRequestIdsTests
{
    /// <summary>The same payment request gives the same key.</summary>
    [Fact]
    public void ForBillingRequest_SameRequest_IsStable()
    {
        var first = GoCardlessRequestIds.ForBillingRequest(
            "INV-1", 1050, "EUR", "https://shop.example.test/back", true);
        var second = GoCardlessRequestIds.ForBillingRequest(
            "INV-1", 1050, "EUR", "https://shop.example.test/back", true);

        Assert.Equal(first, second);
        Assert.StartsWith("hostpanel-billing-request-", first, StringComparison.Ordinal);
        Assert.Equal("hostpanel-billing-request-".Length + 64, first.Length);
    }

    /// <summary>
    /// Changing any part of the request changes the key, so a changed request never gets an earlier one back.
    /// </summary>
    [Fact]
    public void ForBillingRequest_ChangedPart_ChangesTheKey()
    {
        var baseKey = GoCardlessRequestIds.ForBillingRequest(
            "INV-1", 1050, "EUR", "https://shop.example.test/back", true);

        Assert.NotEqual(
            baseKey,
            GoCardlessRequestIds.ForBillingRequest("INV-2", 1050, "EUR", "https://shop.example.test/back", true));
        Assert.NotEqual(
            baseKey,
            GoCardlessRequestIds.ForBillingRequest("INV-1", 1051, "EUR", "https://shop.example.test/back", true));
        Assert.NotEqual(
            baseKey,
            GoCardlessRequestIds.ForBillingRequest("INV-1", 1050, "GBP", "https://shop.example.test/back", true));
        Assert.NotEqual(
            baseKey,
            GoCardlessRequestIds.ForBillingRequest("INV-1", 1050, "EUR", "https://shop.example.test/other", true));
        Assert.NotEqual(
            baseKey,
            GoCardlessRequestIds.ForBillingRequest("INV-1", 1050, "EUR", "https://shop.example.test/back", false));
    }

    /// <summary>Two fields that would read alike when joined without a separator still give different keys.</summary>
    [Fact]
    public void ForBillingRequest_AdjacentFields_KeepTheirBoundaries()
    {
        var first = GoCardlessRequestIds.ForBillingRequest("INV-1", 1050, "EUR", "https://a.example.test", true);
        var second = GoCardlessRequestIds.ForBillingRequest("INV-1" + "1050", 0, "EUR", "https://a.example.test", true);

        Assert.NotEqual(first, second);
    }

    /// <summary>The same host refund id gives the same key, and another id gives another key.</summary>
    [Fact]
    public void ForRefund_HostRefundId_FollowsIt()
    {
        Assert.Equal(GoCardlessRequestIds.ForRefund("abc"), GoCardlessRequestIds.ForRefund("abc"));
        Assert.NotEqual(GoCardlessRequestIds.ForRefund("abc"), GoCardlessRequestIds.ForRefund("abd"));
        Assert.StartsWith("hostpanel-refund-", GoCardlessRequestIds.ForRefund("abc"), StringComparison.Ordinal);
    }

    /// <summary>Two long ids that differ only at the end stay two keys: the id is digested whole, never cut.</summary>
    [Fact]
    public void ForRefund_LongIdsSharingABeginning_AreNotCut()
    {
        var shared = new string('a', 64);

        Assert.NotEqual(GoCardlessRequestIds.ForRefund(shared + "1"), GoCardlessRequestIds.ForRefund(shared + "2"));
    }

    /// <summary>The refund key is the lower-case hex SHA-256 digest of the host refund id behind a prefix.</summary>
    [Fact]
    public void ForRefund_KnownId_IsTheLowerCaseSha256Digest()
    {
        Assert.Equal(
            "hostpanel-refund-ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
            GoCardlessRequestIds.ForRefund("abc"));
    }

    /// <summary>A blank refund id is refused, since it would protect nothing.</summary>
    /// <param name="refundId">The refund id.</param>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void ForRefund_BlankId_Refuses(string refundId)
    {
        Assert.Throws<ArgumentException>(() => GoCardlessRequestIds.ForRefund(refundId));
    }
}
