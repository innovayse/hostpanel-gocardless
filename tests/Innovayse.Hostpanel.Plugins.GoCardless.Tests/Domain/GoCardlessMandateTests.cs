using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Domain;

/// <summary>When a mandate can be charged, who it belongs to, and how its status words are read.</summary>
public sealed class GoCardlessMandateTests
{
    /// <summary>A mandate that is pending submission, submitted or active can be charged.</summary>
    /// <param name="status">The mandate status word.</param>
    [Theory]
    [InlineData("pending_submission")]
    [InlineData("submitted")]
    [InlineData("active")]
    public void IsUsable_ChargeableStatus_IsTrue(string status)
    {
        Assert.True(new GoCardlessMandate("MD1", status, "CU1", "BA1").IsUsable);
    }

    /// <summary>Every other status, an unknown word and a missing status can not be charged.</summary>
    /// <param name="status">The mandate status word.</param>
    [Theory]
    [InlineData("pending_customer_approval")]
    [InlineData("suspended_by_payer")]
    [InlineData("failed")]
    [InlineData("cancelled")]
    [InlineData("expired")]
    [InlineData("consumed")]
    [InlineData("blocked")]
    [InlineData("Active")]
    [InlineData("something_new")]
    [InlineData(null)]
    public void IsUsable_OtherStatus_IsFalse(string? status)
    {
        Assert.False(new GoCardlessMandate("MD1", status, "CU1", "BA1").IsUsable);
    }

    /// <summary>A mandate belongs to exactly the customer it names, and answers only for its own id.</summary>
    [Fact]
    public void BelongsToAndIsFor_ExactIds_AreTrueOnlyForTheNamedOnes()
    {
        var mandate = new GoCardlessMandate("MD1", "active", "CU1", "BA1");

        Assert.True(mandate.BelongsTo("CU1"));
        Assert.False(mandate.BelongsTo("CU2"));
        Assert.False(new GoCardlessMandate("MD1", "active", null, null).BelongsTo("CU1"));
        Assert.True(mandate.IsFor("MD1"));
        Assert.False(mandate.IsFor("MD2"));
    }

    /// <summary>Every mandate status word reads to its member, written out so a renamed member cannot change it.</summary>
    [Fact]
    public void Parse_MandateWord_ReadsToItsMember()
    {
        var words = new Dictionary<GoCardlessMandateStatus, string>
        {
            [GoCardlessMandateStatus.PendingCustomerApproval] = "pending_customer_approval",
            [GoCardlessMandateStatus.PendingSubmission] = "pending_submission",
            [GoCardlessMandateStatus.Submitted] = "submitted",
            [GoCardlessMandateStatus.Active] = "active",
            [GoCardlessMandateStatus.SuspendedByPayer] = "suspended_by_payer",
            [GoCardlessMandateStatus.Failed] = "failed",
            [GoCardlessMandateStatus.Cancelled] = "cancelled",
            [GoCardlessMandateStatus.Expired] = "expired",
            [GoCardlessMandateStatus.Consumed] = "consumed",
            [GoCardlessMandateStatus.Blocked] = "blocked",
        };

        foreach (var (member, word) in words)
        {
            Assert.Equal(member, GoCardlessStatusWords.Parse(word, GoCardlessMandateStatus.Unknown));
        }
    }

    /// <summary>A word with another case, a missing word and a word GoCardless adds later read as unknown.</summary>
    /// <param name="word">The status word.</param>
    [Theory]
    [InlineData("ACTIVE")]
    [InlineData(" active")]
    [InlineData("something_new")]
    [InlineData(null)]
    public void Parse_OtherWord_ReadsAsUnknown(string? word)
    {
        Assert.Equal(
            GoCardlessMandateStatus.Unknown, GoCardlessStatusWords.Parse(word, GoCardlessMandateStatus.Unknown));
    }
}
