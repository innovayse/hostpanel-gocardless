using System.Net;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

/// <summary>One canned answer of the fake GoCardless.</summary>
/// <param name="Status">The HTTP status to answer.</param>
/// <param name="Body">The JSON body to answer.</param>
/// <param name="Interruption">
/// What happens to the request before it is answered, or <see langword="null"/> for nothing. It throws to fail the
/// request, as a broken network does, or waits for the cancellation of the request, as a silent server does.
/// </param>
internal sealed record FakeReply(
    HttpStatusCode Status, string Body, Func<CancellationToken, Task>? Interruption = null);
