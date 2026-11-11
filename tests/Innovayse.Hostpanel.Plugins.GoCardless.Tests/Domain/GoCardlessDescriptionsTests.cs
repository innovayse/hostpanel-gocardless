using Innovayse.Hostpanel.Plugins.GoCardless.Domain;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Domain;

/// <summary>
/// The description of a payment request is cut to a safe length and never in the middle of a character.
/// </summary>
public sealed class GoCardlessDescriptionsTests
{
    /// <summary>A description that is short enough, up to the limit itself, is kept as it is.</summary>
    /// <param name="length">The length of the description in characters.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(GoCardlessDescriptions.MaxLength)]
    public void Fit_ShortText_KeepsIt(int length)
    {
        var description = new string('a', length);

        Assert.Equal(description, GoCardlessDescriptions.Fit(description));
    }

    /// <summary>A longer description is cut to the limit.</summary>
    [Fact]
    public void Fit_LongText_CutsItToTheLimit()
    {
        var fitted = GoCardlessDescriptions.Fit(new string('a', GoCardlessDescriptions.MaxLength + 1));

        Assert.Equal(GoCardlessDescriptions.MaxLength, fitted.Length);
    }

    /// <summary>A surrogate pair that would be split by the cut is dropped whole instead.</summary>
    [Fact]
    public void Fit_SurrogatePairAtTheCut_DoesNotSplitIt()
    {
        var description = new string('a', GoCardlessDescriptions.MaxLength - 1) + "\U0001F600" + "tail";

        var fitted = GoCardlessDescriptions.Fit(description);

        Assert.Equal(GoCardlessDescriptions.MaxLength - 1, fitted.Length);
        Assert.False(char.IsHighSurrogate(fitted[^1]));
    }
}
