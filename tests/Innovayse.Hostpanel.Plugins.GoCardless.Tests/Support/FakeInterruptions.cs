using Innovayse.Hostpanel.Plugins.GoCardless.Infrastructure.Exceptions.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

/// <summary>The ways a request to the fake GoCardless is interrupted before it is answered.</summary>
internal static class FakeInterruptions
{
    /// <summary>The text of the exception a broken connection raises; tests assert it never leaks.</summary>
    public const string ConnectionDetail = "SECRET-CONNECTION-DETAIL";

    /// <summary>Builds the interruption of a request that fails the way a given failure of the call does.</summary>
    /// <param name="kind">The kind of failure: a timeout or a transport failure.</param>
    /// <returns>The interruption, which throws.</returns>
    public static Func<CancellationToken, Task> Of(GoCardlessFailureKind kind)
    {
        if (kind == GoCardlessFailureKind.Timeout)
        {
            return _ => Task.FromException(new TaskCanceledException("the request timed out"));
        }

        return _ => Task.FromException(new HttpRequestException(ConnectionDetail));
    }
}
