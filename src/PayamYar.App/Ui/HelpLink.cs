using PayamYar.App.Localization;
using PayamYar.Infrastructure.Updates;

namespace PayamYar.App.Ui;

/// <summary>"Help &amp; feedback": the issues of the project on GitHub, where a problem is reported or an idea suggested.</summary>
internal static class HelpLink
{
    public static readonly string IssuesUrl = $"https://github.com/{GitHubAppReleaseSource.Repository}/issues";
    public static readonly string PrivacyPolicyUrl = $"https://github.com/{GitHubAppReleaseSource.Repository}/blob/main/PRIVACY.md";

    public static Task OpenAsync() => OpenUrlAsync(IssuesUrl, "issues page");

    public static Task OpenPrivacyPolicyAsync() => OpenUrlAsync(PrivacyPolicyUrl, "privacy policy");

    private static async Task OpenUrlAsync(string url, string label)
    {
        try
        {
            if (!await Launcher.Default.OpenAsync(url))
                await Dialogs.AlertAsync(string.Empty, LocalizationManager.Instance["Chat_LinkOpenFailed"], "OK");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Opening the {label} failed: {ex}");
        }
    }
}
