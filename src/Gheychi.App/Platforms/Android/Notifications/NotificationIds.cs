namespace Gheychi.App.Platforms.Android.Notifications;

internal static class NotificationIds
{
    public const string ChannelMessages = "messages";
    public const string GroupKey = "com.connectix.peyghambar.MESSAGES";
    public const int SummaryId = 1;

    public const string ChannelSpamDigest = "spam_digest";
    public const string SpamDigestGroupKey = "com.connectix.peyghambar.SPAM_DIGEST";
    public const int SpamDigestId = 2;

    public const string ChannelDelivery = "delivery_reports";
    public const string DeliveryGroupKey = "com.connectix.peyghambar.DELIVERY";
    public const string DeliveryTag = "delivery";

    public const string ChannelUpdates = "app_updates";
    public const string UpdateGroupKey = "com.connectix.peyghambar.UPDATES";
    public const int UpdateId = 3;

    public const string ExtraThreadId = "com.connectix.peyghambar.THREAD_ID";
    public const string ExtraAddress = "com.connectix.peyghambar.ADDRESS";
    public const string ExtraName = "com.connectix.peyghambar.NAME";
    public const string ExtraSubId = "com.connectix.peyghambar.SUB_ID";
    public const string ExtraCode = "com.connectix.peyghambar.CODE";
    public const string ExtraOpenSpamTab = "com.connectix.peyghambar.OPEN_SPAM_TAB";
    public const string ExtraOpenAbout = "com.connectix.peyghambar.OPEN_ABOUT";

    private const int ThreadIdBase = 1000;
    private const int ThreadIdRange = 100_000_000;

    public static int ForThread(long threadId) => ThreadIdBase + (int)(threadId % ThreadIdRange);

    /// <summary>Request codes must differ per thread and per action, or the PendingIntents overwrite each other.</summary>
    public static int RequestCode(long threadId, PendingSlot slot) => ForThread(threadId) * 4 + (int)slot;

    public enum PendingSlot
    {
        Open = 0,
        MarkRead = 1,
        Reply = 2,
        CopyCode = 3
    }
}
