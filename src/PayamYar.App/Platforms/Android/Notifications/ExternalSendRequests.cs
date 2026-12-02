using Android.Content;

namespace PayamYar.App.Platforms.Android.Notifications;

/// <summary>
/// What another app asked for: a conversation with a number (a contact's "message" button, an sms: link), a text to
/// send somewhere (the share sheet), or both (a number and the text to start it with).
/// </summary>
public sealed record ExternalSendRequest(string? Address, string? Text, int SubId = 0, int SlotIndex = 0)
{
    public bool HasAddress => !string.IsNullOrWhiteSpace(Address);
}

/// <summary>
/// Kept until the inbox takes it, like <see cref="ChatLaunchRequests"/>: on a cold start the activity receives the
/// intent before any page exists, and from the background it arrives before the activity is visible.
/// </summary>
public static class ExternalSendRequests
{
    private static readonly string[] SmsSchemes = ["sms", "smsto", "mms", "mmsto"];

    private static ExternalSendRequest? _pending;

    public static event Action? Requested;

    public static bool HasPending => Volatile.Read(ref _pending) is not null;

    public static bool HasPendingAddress => Volatile.Read(ref _pending)?.HasAddress == true;

    public static void FromIntent(Intent? intent)
    {
        // An activity brought back from the recent apps gets its old intent again; that is not a new request.
        if (intent is null || (intent.Flags & ActivityFlags.LaunchedFromHistory) != 0 || intent.GetBooleanExtra(HandledExtra, false))
            return;

        var request = intent.Action switch
        {
            Intent.ActionSendto or Intent.ActionView => FromSmsUri(intent),
            Intent.ActionSend => FromShare(intent),
            _ => null
        };

        if (request is null)
            return;

        intent.PutExtra(HandledExtra, true);
        Volatile.Write(ref _pending, request);

        if (ChatPresence.IsAppVisible)
            Requested?.Invoke();
    }

    /// <summary>Called once the activity is visible again, so a request that arrived on the way is acted on.</summary>
    public static void RaiseIfPending()
    {
        if (Volatile.Read(ref _pending) is not null)
            Requested?.Invoke();
    }

    /// <summary>The pending request, if any; each request is handed out once.</summary>
    public static ExternalSendRequest? Take() => Interlocked.Exchange(ref _pending, null);

    private const string HandledExtra = "payamyar.external_handled";

    // "smsto:+98912...?body=Hi", "sms:+98912...;+98935..." (a group: the first one), with the text also given as "sms_body".
    private static ExternalSendRequest? FromSmsUri(Intent intent)
    {
        var data = intent.Data;
        if (data?.Scheme is not { } scheme || !SmsSchemes.Contains(scheme, StringComparer.OrdinalIgnoreCase))
            return null;

        var specific = data.SchemeSpecificPart ?? string.Empty;
        var query = string.Empty;
        var at = specific.IndexOf('?');
        if (at >= 0)
        {
            query = specific[(at + 1)..];
            specific = specific[..at];
        }

        var address = specific.TrimStart('/').Split(',', ';').Select(Uri.UnescapeDataString).FirstOrDefault(a => !string.IsNullOrWhiteSpace(a));
        var text = intent.GetCharSequenceExtra("sms_body")?.ToString() ?? intent.GetCharSequenceExtra(Intent.ExtraText)?.ToString() ?? BodyFrom(query);

        if (string.IsNullOrWhiteSpace(address) && string.IsNullOrEmpty(text))
            return null;

        var (subId, slot) = SimFrom(intent);
        return new ExternalSendRequest(address?.Trim(), text, subId, slot);
    }

    // The extras a Phone app may use to say which SIM the call was on. Android has no standard one for an sms: link, so
    // this reads the names in use; none of them present means the app did not say, and the SIM is chosen as usual.
    // Only a subscription id or the documented 0-based slot index is taken: any other "slot" number is of unknown base.
    private static readonly string[] SubscriptionExtras =
    [
        "android.telephony.extra.SUBSCRIPTION_INDEX", "subscription", "subscription_id", "sub_id", "subId"
    ];

    private static (int SubId, int Slot) SimFrom(Intent intent)
    {
        var subId = 0;
        foreach (var key in SubscriptionExtras)
        {
            if (IntExtra(intent, key) is int value && value > 0)
            {
                subId = value;
                break;
            }
        }

        // 0-based in the extra, 1-based in the app.
        var slot = IntExtra(intent, "android.telephony.extra.SLOT_INDEX") is int index && index >= 0 ? index + 1 : 0;
        return (subId, slot);
    }

    private static int? IntExtra(Intent intent, string key)
    {
        if (intent.Extras is not { } extras || !extras.ContainsKey(key))
            return null;

        return extras.Get(key) switch
        {
            Java.Lang.Integer integer => integer.IntValue(),
            Java.Lang.Long number => (int)number.LongValue(),
            Java.Lang.String text when int.TryParse(text.ToString(), out var parsed) => parsed,
            _ => null
        };
    }

    private static string? BodyFrom(string query)
    {
        foreach (var pair in query.Split('&'))
        {
            var equals = pair.IndexOf('=');
            if (equals > 0 && pair[..equals].Equals("body", StringComparison.OrdinalIgnoreCase))
                return Uri.UnescapeDataString(pair[(equals + 1)..].Replace('+', ' '));
        }

        return null;
    }

    private static ExternalSendRequest? FromShare(Intent intent)
    {
        var text = intent.GetCharSequenceExtra(Intent.ExtraText)?.ToString();
        if (string.IsNullOrEmpty(text))
            text = intent.GetCharSequenceExtra(Intent.ExtraSubject)?.ToString();

        var address = intent.GetStringExtra("address");
        return string.IsNullOrEmpty(text) && string.IsNullOrWhiteSpace(address)
            ? null
            : new ExternalSendRequest(address, text);
    }
}
