using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Tests.Support;

/// <summary>A host API that can be asked to read an order and remembers every order it was asked about.</summary>
internal sealed class RecordingPaymentHostApi : PlainHostApi, IPluginHostPaymentApi
{
    /// <summary>Gets the gateway order ids the host was asked to read, in order.</summary>
    public List<string> Requested { get; } = [];

    /// <inheritdoc/>
    public Task RequestOrderReadAsync(string gatewayOrderId, CancellationToken ct)
    {
        Requested.Add(gatewayOrderId);
        return Task.CompletedTask;
    }
}
