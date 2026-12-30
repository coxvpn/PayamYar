namespace PayamYar.Core.Services;

public enum MessageInfoStatus
{
    Received,
    Sent,
    Delivered,
    Failed,
    Sending,
    Unconfirmed
}

/// <summary>What a carrier's delivery report says about the message.</summary>
public enum DeliveryOutcome
{
    /// <summary>The message reached the phone.</summary>
    Delivered,

    /// <summary>The carrier is still trying, or the report says nothing usable: a final report may follow.</summary>
    Pending,

    /// <summary>The carrier gave up.</summary>
    Failed
}

public static class SmsStatusHelper
{
    public const int TypeInbox = 1;
    public const int TypeSent = 2;
    public const int TypeDraft = 3;
    public const int TypeOutbox = 4;
    public const int TypeFailed = 5;
    public const int TypeQueued = 6;

    public const int StatusNone = -1;
    public const int StatusComplete = 0;
    public const int StatusPending = 32;
    public const int StatusFailed = 64;

    public static bool IsOutgoingType(int type) =>
        type is TypeSent or TypeOutbox or TypeFailed or TypeQueued;

    /// <summary>How long an outgoing message may wait for the radio's answer before its outcome counts as unknown.</summary>
    public const long UnconfirmedAfterMs = 10 * 60 * 1000;

    /// <summary>Only an outgoing message can fail to send; an inbox row carrying a failed status is still received.</summary>
    public static bool HasFailed(int type, int status) =>
        type == TypeFailed || (IsOutgoingType(type) && status == StatusFailed);

    /// <summary>
    /// Still in the outbox long after it was handed to the radio: the result broadcast never came (the phone restarted
    /// mid-send, the radio dropped it). It may or may not have gone out, so it is neither sent nor failed, and sending it
    /// again can deliver it twice.
    /// </summary>
    public static bool IsUnconfirmed(int type, long dateMs, long nowMs) =>
        type == TypeOutbox && nowMs - dateMs > UnconfirmedAfterMs;

    /// <summary>The carrier accepted the message; it may or may not have reached the phone yet.</summary>
    public static bool IsSent(int type, int status) =>
        type == TypeSent && !HasFailed(type, status);

    /// <summary>Sent (single tick) but no delivery report yet: carrier accepted it, phone has not confirmed.</summary>
    public static bool IsUndelivered(int type, int status) =>
        type == TypeSent && status == StatusPending;

    /// <summary>
    /// A delivery report confirmed it (Complete), or it carries no delivery information at all (None: sent before
    /// delivery reports were requested, or by another app), which keeps the old double tick.
    /// </summary>
    public static bool IsDelivered(int type, int status) =>
        !HasFailed(type, status) &&
        (status == StatusComplete || (type == TypeSent && status == StatusNone));

    /// <summary>
    /// Reads the TP-Status of a status report (3GPP TS 23.040): below 32 the message reached the phone, 32-63 the carrier
    /// is still trying, 64 and above it gave up (permanently, or after it stopped trying).
    /// </summary>
    public static DeliveryOutcome ClassifyReport(int tpStatus) =>
        tpStatus < 0 ? DeliveryOutcome.Pending
        : tpStatus < StatusPending ? DeliveryOutcome.Delivered
        : tpStatus < StatusFailed ? DeliveryOutcome.Pending
        : DeliveryOutcome.Failed;

    private static readonly string[] ReactionVerbs =
        ["Liked", "Loved", "Laughed at", "Emphasized", "Questioned", "Disliked"];

    // Samsung writes the quoted text with curly quotes (Liked “…”); other phones use straight ones.
    private const string QuoteChars = "\"“”«»'‘’";

    /// <summary>
    /// An RCS/iMessage reaction delivered as a fallback message ("Liked \"…\"" / "Liked “…”"). It is
    /// incoming, never a failed send, so a row previewing one must not be coloured red/amber by an older
    /// message or by the provider's sticky thread error flag.
    /// </summary>
    public static bool IsReactionPreview(string? snippet)
    {
        if (snippet is null)
            return false;
        var text = TrimMarks(snippet);
        foreach (var verb in ReactionVerbs)
        {
            if (!text.StartsWith(verb, StringComparison.Ordinal))
                continue;
            var rest = text[verb.Length..].TrimStart();
            if (rest.Length > 0 && QuoteChars.Contains(rest[0]))
                return true;
        }
        return false;
    }

    /// <summary>
    /// True only when the inbox preview is the given message itself (the snippet is its body, possibly
    /// truncated). Anchored at the start on purpose: a reaction preview quotes the failed message's text
    /// ("Liked “…”"), so a contains-check would match it and keep the row red.
    /// </summary>
    public static bool PreviewMatchesMessage(string? snippet, string? body)
    {
        var preview = NormalizePreview(snippet);
        var text = NormalizePreview(body);
        if (preview.Length == 0 || text.Length == 0)
            return false;
        return text.StartsWith(preview, StringComparison.Ordinal)
            || preview.StartsWith(text, StringComparison.Ordinal);
    }

    private static string NormalizePreview(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;
        var text = TrimMarks(value).Trim();
        // The provider truncates long snippets with an ellipsis.
        text = text.TrimEnd('…').TrimEnd();
        if (text.EndsWith("...", StringComparison.Ordinal))
            text = text[..^3].TrimEnd();
        return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static string TrimMarks(string value) =>
        value.TrimStart(' ', '\t', '\r', '\n', '‎', '‏', '‪', '‫', '‬', '‭', '‮', '⁦', '⁧', '⁨', '⁩', '﻿');

    public static MessageInfoStatus GetInfoStatus(bool isOutgoing, bool hasFailed, bool isDelivered, bool isSending, bool isUnconfirmed = false) =>
        !isOutgoing ? MessageInfoStatus.Received
        : hasFailed ? MessageInfoStatus.Failed
        : isDelivered ? MessageInfoStatus.Delivered
        : isUnconfirmed ? MessageInfoStatus.Unconfirmed
        : isSending ? MessageInfoStatus.Sending
        : MessageInfoStatus.Sent;
}
