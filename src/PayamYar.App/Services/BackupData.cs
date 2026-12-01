using PayamYar.Core.Services;
using PayamYar.Core.Spam;

namespace PayamYar.App.Services;

/// <summary>Reads what a backup holds out of the app, and puts a restored backup back (see <see cref="BackupFile"/>).</summary>
internal static class BackupData
{
    public static BackupContent Collect()
    {
        var services = IPlatformApplication.Current?.Services;
        var content = new BackupContent
        {
            Tags = NumberAliases.All().ToList(),
            TrustedSenders = services?.GetService<ITrustedSenders>()?.GetAll().ToList() ?? [],
            BlockedSenders = services?.GetService<IBlockedSenders>()?.GetAll().ToList() ?? [],
            AutoCopyDynamicPassword = AppPreferences.AutoCopyDynamicPassword,
            AutoDeleteCodes = AppPreferences.AutoDeleteCodes
        };

        if (services?.GetService<ISpamSettings>() is { } spam)
        {
            content.SpamEnabled = spam.Enabled;
            content.SpamThreshold = spam.Threshold;
            content.SpamRetentionDays = spam.RetentionDays;
        }

        // Only what the user wrote: a built-in reply is in the app already, in whatever language it is then.
        var replies = QuickReplies.All();
        for (var i = 0; i < QuickReplies.Count; i++)
            content.QuickReplies.Add(replies[i] == QuickReplies.Default(i) ? string.Empty : replies[i]);

        return content;
    }

    /// <summary>Puts the content back, merging with what is there: nothing is removed. Returns how many items were taken.</summary>
    public static int Apply(BackupContent content)
    {
        var services = IPlatformApplication.Current?.Services;
        var taken = NumberAliases.Merge(content.Tags);

        if (services?.GetService<ITrustedSenders>() is { } trusted)
        {
            foreach (var sender in content.TrustedSenders)
            {
                trusted.SetTrusted(sender, true);
                taken++;
            }
        }

        if (services?.GetService<IBlockedSenders>() is { } blocked)
        {
            foreach (var sender in content.BlockedSenders)
            {
                blocked.SetBlocked(sender, true);
                taken++;
            }
        }

        if (services?.GetService<ISpamSettings>() is { } spam)
        {
            if (content.SpamEnabled is { } enabled)
                spam.Enabled = enabled;
            if (content.SpamThreshold is { } threshold)
                spam.Threshold = threshold;
            if (content.SpamRetentionDays is { } days)
                spam.RetentionDays = days;
        }

        for (var i = 0; i < Math.Min(QuickReplies.Count, content.QuickReplies.Count); i++)
        {
            if (string.IsNullOrWhiteSpace(content.QuickReplies[i]))
                continue;

            QuickReplies.Set(i, content.QuickReplies[i]);
            taken++;
        }

        if (content.AutoCopyDynamicPassword is { } copy)
            AppPreferences.AutoCopyDynamicPassword = copy;
        if (content.AutoDeleteCodes is { } delete && delete != AppPreferences.AutoDeleteCodes)
            AppPreferences.AutoDeleteCodes = delete;

        return taken;
    }
}
