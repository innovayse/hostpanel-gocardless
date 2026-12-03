using Innovayse.Hostpanel.Plugins.GoCardless.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>
/// Reads GoCardless's lower-case, underscore separated status words into this plugin's enums. A word is understood only
/// when it is exactly one of the words written out below, so nothing else is ever read as a status, and renaming a
/// member of an enum cannot change the word it stands for.
/// </summary>
internal static class GoCardlessStatusWords
{
    /// <summary>
    /// The member of each payment status for the exact word GoCardless sends; <c>Unknown</c> has no word.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, GoCardlessPaymentStatus> PaymentWords =
        new Dictionary<string, GoCardlessPaymentStatus>(StringComparer.Ordinal)
        {
            ["pending_customer_approval"] = GoCardlessPaymentStatus.PendingCustomerApproval,
            ["pending_submission"] = GoCardlessPaymentStatus.PendingSubmission,
            ["submitted"] = GoCardlessPaymentStatus.Submitted,
            ["confirmed"] = GoCardlessPaymentStatus.Confirmed,
            ["paid_out"] = GoCardlessPaymentStatus.PaidOut,
            ["cancelled"] = GoCardlessPaymentStatus.Cancelled,
            ["customer_approval_denied"] = GoCardlessPaymentStatus.CustomerApprovalDenied,
            ["failed"] = GoCardlessPaymentStatus.Failed,
            ["charged_back"] = GoCardlessPaymentStatus.ChargedBack,
        };

    /// <summary>The member of each billing request status for the exact word GoCardless sends.</summary>
    private static readonly IReadOnlyDictionary<string, GoCardlessBillingRequestStatus> BillingRequestWords =
        new Dictionary<string, GoCardlessBillingRequestStatus>(StringComparer.Ordinal)
        {
            ["pending"] = GoCardlessBillingRequestStatus.Pending,
            ["ready_to_fulfil"] = GoCardlessBillingRequestStatus.ReadyToFulfil,
            ["fulfilling"] = GoCardlessBillingRequestStatus.Fulfilling,
            ["fulfilled"] = GoCardlessBillingRequestStatus.Fulfilled,
            ["cancelled"] = GoCardlessBillingRequestStatus.Cancelled,
        };

    /// <summary>The member of each mandate status for the exact word GoCardless sends.</summary>
    private static readonly IReadOnlyDictionary<string, GoCardlessMandateStatus> MandateWords =
        new Dictionary<string, GoCardlessMandateStatus>(StringComparer.Ordinal)
        {
            ["pending_customer_approval"] = GoCardlessMandateStatus.PendingCustomerApproval,
            ["pending_submission"] = GoCardlessMandateStatus.PendingSubmission,
            ["submitted"] = GoCardlessMandateStatus.Submitted,
            ["active"] = GoCardlessMandateStatus.Active,
            ["suspended_by_payer"] = GoCardlessMandateStatus.SuspendedByPayer,
            ["failed"] = GoCardlessMandateStatus.Failed,
            ["cancelled"] = GoCardlessMandateStatus.Cancelled,
            ["expired"] = GoCardlessMandateStatus.Expired,
            ["consumed"] = GoCardlessMandateStatus.Consumed,
            ["blocked"] = GoCardlessMandateStatus.Blocked,
        };

    /// <summary>The member of each refund status for the exact word GoCardless sends.</summary>
    private static readonly IReadOnlyDictionary<string, GoCardlessRefundStatus> RefundWords =
        new Dictionary<string, GoCardlessRefundStatus>(StringComparer.Ordinal)
        {
            ["created"] = GoCardlessRefundStatus.Created,
            ["pending_submission"] = GoCardlessRefundStatus.PendingSubmission,
            ["submitted"] = GoCardlessRefundStatus.Submitted,
            ["paid"] = GoCardlessRefundStatus.Paid,
            ["cancelled"] = GoCardlessRefundStatus.Cancelled,
            ["bounced"] = GoCardlessRefundStatus.Bounced,
            ["funds_returned"] = GoCardlessRefundStatus.FundsReturned,
        };

    /// <summary>The member of each event resource type for the exact word GoCardless sends; others are unknown.</summary>
    private static readonly IReadOnlyDictionary<string, GoCardlessEventResource> EventResourceWords =
        new Dictionary<string, GoCardlessEventResource>(StringComparer.Ordinal)
        {
            ["billing_requests"] = GoCardlessEventResource.BillingRequests,
            ["payments"] = GoCardlessEventResource.Payments,
        };

    /// <summary>The member of each event action for the exact word GoCardless sends; others are unknown.</summary>
    private static readonly IReadOnlyDictionary<string, GoCardlessEventAction> EventActionWords =
        new Dictionary<string, GoCardlessEventAction>(StringComparer.Ordinal)
        {
            ["fulfilled"] = GoCardlessEventAction.Fulfilled,
            ["cancelled"] = GoCardlessEventAction.Cancelled,
            ["failed"] = GoCardlessEventAction.Failed,
            ["charged_back"] = GoCardlessEventAction.ChargedBack,
        };

    /// <summary>
    /// Reads a payment status word such as <c>paid_out</c>. The word must match exactly: a word with a different case,
    /// with spaces around it, with a sign, a number, or several words in a list is not understood and answers
    /// <paramref name="unknown"/>, so a status GoCardless adds later never throws and never counts as success.
    /// </summary>
    /// <param name="raw">The status word as GoCardless sent it; may be <see langword="null"/>.</param>
    /// <param name="unknown">The member to answer for a word that is not understood.</param>
    /// <returns>The member that names the word, or <paramref name="unknown"/>.</returns>
    public static GoCardlessPaymentStatus Parse(string? raw, GoCardlessPaymentStatus unknown)
    {
        return Read(PaymentWords, raw, unknown);
    }

    /// <summary>Reads a billing request status word, by the same exact match as a payment status word.</summary>
    /// <param name="raw">The status word as GoCardless sent it; may be <see langword="null"/>.</param>
    /// <param name="unknown">The member to answer for a word that is not understood.</param>
    /// <returns>The member that names the word, or <paramref name="unknown"/>.</returns>
    public static GoCardlessBillingRequestStatus Parse(string? raw, GoCardlessBillingRequestStatus unknown)
    {
        return Read(BillingRequestWords, raw, unknown);
    }

    /// <summary>Reads a refund status word, by the same exact match as a payment status word.</summary>
    /// <param name="raw">The status word as GoCardless sent it; may be <see langword="null"/>.</param>
    /// <param name="unknown">The member to answer for a word that is not understood.</param>
    /// <returns>The member that names the word, or <paramref name="unknown"/>.</returns>
    public static GoCardlessRefundStatus Parse(string? raw, GoCardlessRefundStatus unknown)
    {
        return Read(RefundWords, raw, unknown);
    }

    /// <summary>Reads a mandate status word, by the same exact match as a payment status word.</summary>
    /// <param name="raw">The status word as GoCardless sent it; may be <see langword="null"/>.</param>
    /// <param name="unknown">The member to answer for a word that is not understood.</param>
    /// <returns>The member that names the word, or <paramref name="unknown"/>.</returns>
    public static GoCardlessMandateStatus Parse(string? raw, GoCardlessMandateStatus unknown)
    {
        return Read(MandateWords, raw, unknown);
    }

    /// <summary>Reads the resource type word of a webhook event, by the same exact match as a payment status word.</summary>
    /// <param name="raw">The resource type word as GoCardless sent it; may be <see langword="null"/>.</param>
    /// <param name="unknown">The member to answer for a word that is not understood.</param>
    /// <returns>The member that names the word, or <paramref name="unknown"/>.</returns>
    public static GoCardlessEventResource Parse(string? raw, GoCardlessEventResource unknown)
    {
        return Read(EventResourceWords, raw, unknown);
    }

    /// <summary>Reads the action word of a webhook event, by the same exact match as a payment status word.</summary>
    /// <param name="raw">The action word as GoCardless sent it; may be <see langword="null"/>.</param>
    /// <param name="unknown">The member to answer for a word that is not understood.</param>
    /// <returns>The member that names the word, or <paramref name="unknown"/>.</returns>
    public static GoCardlessEventAction Parse(string? raw, GoCardlessEventAction unknown)
    {
        return Read(EventActionWords, raw, unknown);
    }

    /// <summary>Looks a word up in the table of one enum.</summary>
    /// <typeparam name="TEnum">The status enum.</typeparam>
    /// <param name="words">The words of the enum.</param>
    /// <param name="raw">The status word as GoCardless sent it; may be <see langword="null"/>.</param>
    /// <param name="unknown">The member to answer for a word that is not in the table.</param>
    /// <returns>The member the table names for the word, or <paramref name="unknown"/>.</returns>
    private static TEnum Read<TEnum>(IReadOnlyDictionary<string, TEnum> words, string? raw, TEnum unknown)
        where TEnum : struct, Enum
    {
        return raw is not null && words.TryGetValue(raw, out var value) ? value : unknown;
    }
}
