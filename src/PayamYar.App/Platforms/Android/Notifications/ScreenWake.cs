using Android.App;
using Android.Content;
using Android.OS;

namespace PayamYar.App.Platforms.Android.Notifications;

/// <summary>
/// Turns the screen on for a few seconds when a new message arrives, as Samsung Messages does. A notification with sound
/// does not always light a dark screen (it depends on the phone maker's own settings), so the app asks for it itself.
/// </summary>
internal static class ScreenWake
{
    private const long HoldMillis = 4000;

    public static void Wake(Context context)
    {
        try
        {
            if (context.GetSystemService(Context.PowerService) is not PowerManager power || power.IsInteractive)
                return;

            // Do Not Disturb (or any other filter) means the user asked for quiet: stay dark.
            if (context.GetSystemService(Context.NotificationService) is NotificationManager manager &&
                manager.CurrentInterruptionFilter is not (InterruptionFilter.All or InterruptionFilter.Unknown))
                return;

            // The only way a background receiver can light the screen; "deprecated" still works for this.
#pragma warning disable CS0618
            var wake = power.NewWakeLock(
                WakeLockFlags.ScreenBright | WakeLockFlags.AcquireCausesWakeup | WakeLockFlags.OnAfterRelease,
                "PayamYar:NewMessage");
#pragma warning restore CS0618
            wake?.Acquire(HoldMillis);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Turning the screen on for a message failed: {ex}");
        }
    }
}
