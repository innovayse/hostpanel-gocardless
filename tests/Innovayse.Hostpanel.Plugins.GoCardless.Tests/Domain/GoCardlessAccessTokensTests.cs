using Innovayse.Hostpanel.Plugins.GoCardless.Domain;
using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Domain;

/// <summary>The shape of access tokens: a token belongs to exactly one environment.</summary>
public sealed class GoCardlessAccessTokensTests
{
    /// <summary>
    /// A token matches only the mode whose prefix it starts with, and the prefix alone is not a token.
    /// </summary>
    /// <param name="sandbox">Whether the mode asked about is the sandbox; otherwise it is live.</param>
    /// <param name="token">The token.</param>
    /// <param name="expected">Whether the token matches the mode.</param>
    [Theory]
    [InlineData(true, "sandbox_abc123", true)]
    [InlineData(true, "live_abc123", false)]
    [InlineData(true, "sandbox_", false)]
    [InlineData(true, "SANDBOX_abc123", false)]
    [InlineData(true, "", false)]
    [InlineData(false, "live_abc123", true)]
    [InlineData(false, "sandbox_abc123", false)]
    [InlineData(false, "live_", false)]
    [InlineData(false, "abc123", false)]
    public void Matches_TokenOfTheMode_AcceptsOnlyThatToken(bool sandbox, string token, bool expected)
    {
        var mode = sandbox ? GoCardlessMode.Sandbox : GoCardlessMode.Live;

        Assert.Equal(expected, GoCardlessAccessTokens.Matches(mode, token));
    }

    /// <summary>Each mode has its own prefix.</summary>
    [Fact]
    public void Prefix_EachMode_HasItsOwnPrefix()
    {
        Assert.Equal("sandbox_", GoCardlessAccessTokens.Prefix(GoCardlessMode.Sandbox));
        Assert.Equal("live_", GoCardlessAccessTokens.Prefix(GoCardlessMode.Live));
    }

    /// <summary>A mode that is not defined has no prefix, so a token is never matched against a guess.</summary>
    [Fact]
    public void Prefix_UndefinedMode_Refuses()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GoCardlessAccessTokens.Prefix((GoCardlessMode)0));
    }
}
