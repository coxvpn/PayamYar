using PayamYar.Core.Services;

namespace PayamYar.App.Services;

/// <summary>Deletes code messages a day after they arrived, when the setting is on (see <see cref="CodeCleanup"/>).</summary>
public static class CodeCleaner
{
    // Opening the inbox is the trigger, and it happens often: a look every few minutes is enough.
    private static readonly TimeSpan MinGap = TimeSpan.FromMinutes(10);
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTime _lastCheck = DateTime.MinValue;

    public static async Task RunAsync(ISmsService sms)
    {
        if (!AppPreferences.AutoDeleteCodes || DateTime.UtcNow - _lastCheck < MinGap || !await Gate.WaitAsync(0))
            return;

        try
        {
            // Without the default-app role a delete is refused, and a run that did nothing must not count as done.
            if (!sms.IsDefaultSmsApp())
                return;

            _lastCheck = DateTime.UtcNow;
            var now = DateTimeOffset.Now;
            var lastRun = AppPreferences.CodeCleanupLastRun;
            // Only what turned a day old since the last run; the whole inbox on the first one. An hour of slack for clock changes.
            var from = lastRun == 0 ? 0 : Math.Max(0, CodeCleanup.CutoffMillis(DateTimeOffset.FromUnixTimeMilliseconds(lastRun)) - (long)TimeSpan.FromHours(1).TotalMilliseconds);
            var received = await Task.Run(() => sms.GetReceivedMessagesBetweenAsync(from, CodeCleanup.CutoffMillis(now)));
            var expired = CodeCleanup.Expired(received, now);
            if (expired.Count > 0)
                await sms.RemoveReceivedAsync(expired);

            AppPreferences.CodeCleanupLastRun = now.ToUnixTimeMilliseconds();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Deleting old code messages failed: {ex}");
        }
        finally
        {
            Gate.Release();
        }
    }
}
