using Android.Content;
using Android.Content.PM;
using PayamYar.App.Services;

namespace PayamYar.App.Platforms.Android;

/// <summary>
/// The launcher icon. AndroidManifest.xml declares one launcher alias per icon, and the one that is enabled is the
/// icon on the home screen and in the app drawer; switching enables one alias and disables the others.
/// </summary>
internal static class AppIconSwitcher
{
    /// <summary>Icon id (an AppPreferences.Icon* value) and its launcher alias, the PayamYar icon first.</summary>
    public static readonly IReadOnlyList<(string Icon, string Alias)> Icons =
    [
        // The name MainActivity had before the aliases, kept so an update leaves the existing home-screen icon in place.
        (AppPreferences.IconPayamYar, "crc6426d4b22b25096775.MainActivity"),
        (AppPreferences.IconStock, "com.connectix.payamyar.LauncherStock"),
        (AppPreferences.IconBubble, "com.connectix.payamyar.LauncherBubble"),
        (AppPreferences.IconDots, "com.connectix.payamyar.LauncherDots"),
        (AppPreferences.IconForum, "com.connectix.payamyar.LauncherForum"),
        (AppPreferences.IconLight, "com.connectix.payamyar.LauncherLight")
    ];

    /// <summary>
    /// The icon id the phone shows now. Asks the system, so it is for the Appearance screen and not for start-up.
    /// </summary>
    public static string Current()
    {
        var context = Platform.AppContext;
        // A fresh install has no explicit component state, so the manifest decides: the blue icon
        // (LauncherBubble) is the enabled one there. An icon picked in Appearance is stored as an
        // explicit Enabled state, which Android keeps across updates, so it wins here.
        foreach (var (icon, alias) in Icons)
        {
            if (context.PackageManager?.GetComponentEnabledSetting(new ComponentName(context, alias)) == ComponentEnabledState.Enabled)
                return icon;
        }

        return AppPreferences.IconBubble;
    }

    /// <summary>
    /// Shows the icon with that id. The new alias is enabled before the others are disabled, so the app is never
    /// without a launcher entry, and DontKillApp keeps the running app alive while the launcher redraws.
    /// </summary>
    public static void Apply(string icon)
    {
        var context = Platform.AppContext;
        if (context.PackageManager is not { } packages)
            return;

        var on = Icons.FirstOrDefault(i => i.Icon == icon);
        if (on.Alias is null)
            on = Icons.First(i => i.Icon == AppPreferences.IconBubble);

        packages.SetComponentEnabledSetting(new ComponentName(context, on.Alias), ComponentEnabledState.Enabled, ComponentEnableOption.DontKillApp);
        foreach (var (_, alias) in Icons)
        {
            if (alias != on.Alias)
                packages.SetComponentEnabledSetting(new ComponentName(context, alias), ComponentEnabledState.Disabled, ComponentEnableOption.DontKillApp);
        }

        AppPreferences.AppIcon = on.Icon;
    }
}
