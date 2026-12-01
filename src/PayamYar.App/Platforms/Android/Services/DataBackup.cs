using System.Text;
using Android.Content;
using PayamYar.App.Services;
using PayamYar.Core.Services;
using AndroidUri = global::Android.Net.Uri;

namespace PayamYar.App.Platforms.Android.Services;

internal enum BackupOutcome
{
    Cancelled,
    Done,
    Empty,
    Failed
}

internal readonly record struct BackupResult(BackupOutcome Outcome, int Count);

/// <summary>
/// Saves the backup (tags, trusted and blocked senders, settings) to a file the user picks (Downloads, Drive, anywhere)
/// and restores it from one, so it survives an uninstall or a new phone. The system file picker does the choosing, so
/// no storage permission is needed.
/// </summary>
internal static class DataBackup
{
    private const int MaxFileChars = 2_000_000;

    /// <summary>Asks where to save the file, then writes it. <paramref name="done"/> runs on the main thread.</summary>
    public static void Export(Action<BackupResult> done)
    {
        void OnPicked(AndroidUri? uri)
        {
            MainActivity.TagsExportPicked -= OnPicked;
            if (uri is null)
            {
                done(new BackupResult(BackupOutcome.Cancelled, 0));
                return;
            }

            _ = Task.Run(() =>
            {
                var result = Write(uri);
                MainThread.BeginInvokeOnMainThread(() => done(result));
            });
        }

        try
        {
            var activity = Platform.CurrentActivity;
            if (activity is null)
            {
                done(new BackupResult(BackupOutcome.Failed, 0));
                return;
            }

            var intent = new Intent(Intent.ActionCreateDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType("application/json");
            intent.PutExtra(Intent.ExtraTitle, BackupFile.FileName);

            MainActivity.TagsExportPicked += OnPicked;
            activity.StartActivityForResult(intent, MainActivity.TagsExportRequestCode);
        }
        catch (Exception ex)
        {
            MainActivity.TagsExportPicked -= OnPicked;
            System.Diagnostics.Debug.WriteLine($"Opening the file picker to save the backup failed: {ex}");
            done(new BackupResult(BackupOutcome.Failed, 0));
        }
    }

    /// <summary>Asks which file to restore from, then puts its content back (merging with what is there). <paramref name="done"/> runs on the main thread.</summary>
    public static void Import(Action<BackupResult> done)
    {
        void OnPicked(AndroidUri? uri)
        {
            MainActivity.TagsImportPicked -= OnPicked;
            if (uri is null)
            {
                done(new BackupResult(BackupOutcome.Cancelled, 0));
                return;
            }

            _ = Task.Run(() =>
            {
                var result = Read(uri);
                MainThread.BeginInvokeOnMainThread(() => done(result));
            });
        }

        try
        {
            var activity = Platform.CurrentActivity;
            if (activity is null)
            {
                done(new BackupResult(BackupOutcome.Failed, 0));
                return;
            }

            var intent = new Intent(Intent.ActionOpenDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType("*/*");

            MainActivity.TagsImportPicked += OnPicked;
            activity.StartActivityForResult(intent, MainActivity.TagsImportRequestCode);
        }
        catch (Exception ex)
        {
            MainActivity.TagsImportPicked -= OnPicked;
            System.Diagnostics.Debug.WriteLine($"Opening the file picker to restore the backup failed: {ex}");
            done(new BackupResult(BackupOutcome.Failed, 0));
        }
    }

    private static BackupResult Write(AndroidUri uri)
    {
        try
        {
            var content = BackupData.Collect();
            var bytes = new UTF8Encoding(false).GetBytes(BackupFile.Write(content));

            // "wt" truncates: saving over an older, longer file must not leave its tail behind.
            using var output = Platform.AppContext.ContentResolver?.OpenOutputStream(uri, "wt");
            if (output is null)
                return new BackupResult(BackupOutcome.Failed, 0);

            output.Write(bytes, 0, bytes.Length);
            output.Flush();
            return new BackupResult(BackupOutcome.Done, content.ItemCount);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Saving the backup failed: {ex}");
            return new BackupResult(BackupOutcome.Failed, 0);
        }
    }

    private static BackupResult Read(AndroidUri uri)
    {
        try
        {
            using var input = Platform.AppContext.ContentResolver?.OpenInputStream(uri);
            if (input is null)
                return new BackupResult(BackupOutcome.Failed, 0);

            using var reader = new StreamReader(input, Encoding.UTF8);
            var buffer = new char[MaxFileChars + 1];
            var read = reader.ReadBlock(buffer, 0, buffer.Length);
            if (read > MaxFileChars)
                return new BackupResult(BackupOutcome.Failed, 0);

            var content = BackupFile.Parse(new string(buffer, 0, read));
            if (!content.HasAnything)
                return new BackupResult(BackupOutcome.Empty, 0);

            return new BackupResult(BackupOutcome.Done, BackupData.Apply(content));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Restoring the backup failed: {ex}");
            return new BackupResult(BackupOutcome.Failed, 0);
        }
    }
}
