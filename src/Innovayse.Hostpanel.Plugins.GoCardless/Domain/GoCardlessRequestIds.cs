using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>Builds the idempotency keys GoCardless deduplicates a create-billing-request or refund call by.</summary>
internal static class GoCardlessRequestIds
{
    /// <summary>The prefix of the key of a create-billing-request call.</summary>
    private const string BillingRequestPrefix = "billing-request";

    /// <summary>The prefix of the key of a refund call.</summary>
    private const string RefundPrefix = "refund";

    /// <summary>
    /// The separator between the fields that are hashed; none of them can contain a line break, so two different sets
    /// of fields never hash to the same digest.
    /// </summary>
    private const char FieldSeparator = '\n';

    /// <summary>
    /// Builds the key for creating a billing request. It is a digest of everything that defines the payment, so the
    /// same request repeated after a timeout meets the first billing request, while a request with a changed amount,
    /// currency, return address or fallback choice is a new key and never gets the earlier billing request back. The
    /// full digest is used and nothing is cut off, so two long order numbers that differ only at the end cannot
    /// collide, which keeps two payments apart.
    /// </summary>
    /// <param name="orderNumber">The host's order number.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="currencyAlpha">The alpha code of the currency.</param>
    /// <param name="returnUrl">The address the payer is returned to.</param>
    /// <param name="bankDebitFallback">Whether the payer may fall back to a bank debit.</param>
    /// <returns>The key.</returns>
    public static string ForBillingRequest(
        string orderNumber, long amountMinor, string currencyAlpha, string returnUrl, bool bankDebitFallback)
    {
        var text = string.Join(
            FieldSeparator,
            orderNumber,
            amountMinor.ToString(CultureInfo.InvariantCulture),
            currencyAlpha,
            returnUrl,
            bankDebitFallback.ToString(CultureInfo.InvariantCulture));
        return $"hostpanel-{BillingRequestPrefix}-{Digest(text)}";
    }

    /// <summary>
    /// Builds the key for a refund from the host's stable refund id. The host reuses the id on every retry of one
    /// refund and gives another refund another id, so a retry meets the first refund instead of making a second one.
    /// The id is digested whole, never cut, so two ids that share a beginning stay two operations.
    /// </summary>
    /// <param name="refundId">The host's refund id, opaque ASCII of at most 64 characters.</param>
    /// <returns>The key.</returns>
    /// <exception cref="ArgumentException"><paramref name="refundId"/> is null, empty or white space.</exception>
    public static string ForRefund(string refundId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refundId);
        return $"hostpanel-{RefundPrefix}-{Digest(refundId)}";
    }

    /// <summary>Hashes a text to lower-case hexadecimal.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The 64 character SHA-256 digest.</returns>
    private static string Digest(string text)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    }
}
