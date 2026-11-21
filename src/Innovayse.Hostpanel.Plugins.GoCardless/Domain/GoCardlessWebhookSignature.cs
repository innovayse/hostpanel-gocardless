using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>
/// Checks the signature of a GoCardless webhook delivery: the lower case hex of the HMAC-SHA256 of the raw request body,
/// keyed with the secret of the webhook endpoint, sent in the <c>Webhook-Signature</c> header.
/// </summary>
internal static class GoCardlessWebhookSignature
{
    /// <summary>The name of the request header that carries the signature.</summary>
    public const string HeaderName = "Webhook-Signature";

    /// <summary>Tells whether a signature is the one the secret makes for a body.</summary>
    /// <param name="body">The raw request body, exactly as it was received.</param>
    /// <param name="signature">The signature header value; may be <see langword="null"/>.</param>
    /// <param name="secret">The secret of the webhook endpoint.</param>
    /// <returns>
    /// <see langword="true"/> only when the signature equals the expected one. The comparison takes the same time
    /// whatever the signature holds, so a sender learns nothing from how long a refusal takes.
    /// </returns>
    public static bool Matches(ReadOnlySpan<byte> body, string? signature, string secret)
    {
        if (string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        var expected = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body));
        var given = Encoding.ASCII.GetBytes(signature.Trim().ToUpperInvariant());
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), given);
    }
}
