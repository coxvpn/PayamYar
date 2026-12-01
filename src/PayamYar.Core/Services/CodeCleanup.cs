using PayamYar.Core.Spam;

namespace PayamYar.Core.Services;

/// <summary>
/// Which received messages the "delete codes after a day" setting removes: a message whose whole point is a one-time
/// code, a day after it arrived. A code is dead long before that, and a bank's code left on the phone is only a risk.
/// </summary>
public static class CodeCleanup
{
    /// <summary>How long a code message stays.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);

    /// <summary>Messages dated before this are old enough to go.</summary>
    public static long CutoffMillis(DateTimeOffset now) => now.Subtract(MaxAge).ToUnixTimeMilliseconds();

    /// <summary>
    /// A message the detector is sure holds a code (the same bar as filling a code in unasked). A message with a number
    /// that only might be a code is kept: deleting a message that mattered cannot be undone.
    /// </summary>
    public static bool IsCodeMessage(string? body) => OtpDetector.Find(body) is { IsConfident: true };

    /// <summary>The messages to delete: code messages older than <see cref="MaxAge"/>, never a contact's.</summary>
    public static IReadOnlyList<ReceivedSms> Expired(IEnumerable<ReceivedSms> messages, DateTimeOffset now)
    {
        var cutoff = CutoffMillis(now);
        return messages
            .Where(m => !m.FromContact && m.DateMillis < cutoff && IsCodeMessage(m.Body))
            .ToList();
    }
}
