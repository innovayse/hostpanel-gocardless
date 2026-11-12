using System.Net;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Infrastructure;

/// <summary>
/// The failure of a call: every kind has its own words in the message, a kind nobody described is refused, and the
/// numbers of the kinds are fixed.
/// </summary>
public sealed class GoCardlessApiExceptionTests
{
    /// <summary>The operation every message of these tests names.</summary>
    private const string Operation = "get billing request";

    /// <summary>Every kind has its own words, and the message names the operation, the status and the codes.</summary>
    [Fact]
    public void Constructor_EveryKind_BuildsADistinctMessage()
    {
        var messages = new List<string>();
        foreach (var kind in Enum.GetValues<GoCardlessFailureKind>())
        {
            var ex = new GoCardlessApiException(
                Operation, kind, HttpStatusCode.TooManyRequests, "invalid_api_usage", "rate_limit_exceeded");

            Assert.StartsWith("GoCardless " + Operation + " failed: ", ex.Message, StringComparison.Ordinal);
            Assert.Contains("HTTP 429", ex.Message, StringComparison.Ordinal);
            Assert.Contains("(invalid_api_usage, rate_limit_exceeded)", ex.Message, StringComparison.Ordinal);
            Assert.Null(ex.InnerException);
            messages.Add(ex.Message);
        }

        Assert.Equal(messages.Count, messages.Distinct().Count());
    }

    /// <summary>A kind nobody described is refused instead of being given words that do not fit.</summary>
    [Fact]
    public void Constructor_UndefinedKind_Refuses()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new GoCardlessApiException(Operation, (GoCardlessFailureKind)99));
    }

    /// <summary>
    /// The numbers of the kinds never change and are never reused: 5 and 6 are retired, so the rate limit and the
    /// server error took 8 and 9.
    /// </summary>
    /// <param name="name">The name of the kind.</param>
    /// <param name="number">The number the kind has.</param>
    [Theory]
    [InlineData(nameof(GoCardlessFailureKind.VendorError), 1)]
    [InlineData(nameof(GoCardlessFailureKind.UnreadableBody), 2)]
    [InlineData(nameof(GoCardlessFailureKind.Timeout), 3)]
    [InlineData(nameof(GoCardlessFailureKind.Transport), 4)]
    [InlineData(nameof(GoCardlessFailureKind.RedirectedAway), 7)]
    [InlineData(nameof(GoCardlessFailureKind.RateLimited), 8)]
    [InlineData(nameof(GoCardlessFailureKind.ServerError), 9)]
    public void FailureKind_EveryKind_KeepsItsNumber(string name, int number)
    {
        Assert.Equal(number, (int)Enum.Parse<GoCardlessFailureKind>(name));
    }

    /// <summary>The retired numbers 5 and 6 belong to no kind.</summary>
    /// <param name="number">A retired number.</param>
    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public void FailureKind_RetiredNumber_BelongsToNoKind(int number)
    {
        Assert.False(Enum.IsDefined(typeof(GoCardlessFailureKind), number));
    }
}
