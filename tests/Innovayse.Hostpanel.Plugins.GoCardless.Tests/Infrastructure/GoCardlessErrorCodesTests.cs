using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Infrastructure;

/// <summary>Which error codes from GoCardless may enter a message or a log line.</summary>
public sealed class GoCardlessErrorCodesTests
{
    /// <summary>
    /// A code of lower case letters, digits and underscores, 1 to 64 characters, is accepted as it is.
    /// </summary>
    /// <param name="code">The code.</param>
    [Theory]
    [InlineData("invalid_api_usage")]
    [InlineData("resource_not_found")]
    [InlineData("a")]
    [InlineData("code_42")]
    public void Accept_CodeShape_AcceptsALowerCaseCode(string code)
    {
        Assert.Equal(code, GoCardlessErrorCodes.Accept(code));
    }

    /// <summary>The longest accepted code has 64 characters; one more is refused.</summary>
    [Fact]
    public void Accept_Length_StopsAtSixtyFour()
    {
        Assert.NotNull(GoCardlessErrorCodes.Accept(new string('a', 64)));
        Assert.Null(GoCardlessErrorCodes.Accept(new string('a', 65)));
    }

    /// <summary>A missing code, an upper case one, one with spaces, a hyphen or a line break is refused.</summary>
    /// <param name="code">The code.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Invalid_Api_Usage")]
    [InlineData("free text")]
    [InlineData("with-hyphen")]
    [InlineData("line\nbreak")]
    [InlineData("trailing\n")]
    [InlineData("café")]
    public void Accept_CodeOfAnotherShape_Refuses(string? code)
    {
        Assert.Null(GoCardlessErrorCodes.Accept(code));
    }
}
