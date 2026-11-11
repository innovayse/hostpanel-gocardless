namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

/// <summary>
/// A handler that fails every request with an exception of the test's choosing, as a broken network would.
/// </summary>
internal sealed class FaultingHttpMessageHandler : HttpMessageHandler
{
    /// <summary>Builds the exception a request fails with, from the cancellation token of that request.</summary>
    private readonly Func<CancellationToken, Exception> _fault;

    /// <summary>Initializes the handler.</summary>
    /// <param name="fault">Builds the exception every request fails with.</param>
    public FaultingHttpMessageHandler(Func<CancellationToken, Exception> fault)
    {
        _fault = fault;
    }

    /// <summary>Fails the request.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Never returns a response.</returns>
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        throw _fault(cancellationToken);
    }
}
