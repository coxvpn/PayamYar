using System.Text;
using Android.Content;
using PayamYar.App.Services;
using PayamYar.Core.Services;
using AndroidUri = global::Android.Net.Uri;

namespace PayamYar.App.Platforms.Android.Services;

internal enum TagBackupOutcome
{
    Cancelled,
    Done,
    Empty,
    Failed
}

internal readonly record struct TagBackupResult(TagBackupOutcome Outcome, int Count);

/// <summary>
/// Saves the tags to a text file the user picks (Downloads, Drive, anywhere) and restores them from one, so they
/// survive an uninstall. The system file picker does the choosing, so no storage permission is needed.
/// </summary>
internal static class TagBackup
{
    private const int MaxFileChars = 2_000_000;

    /// <summary>Asks where to save the file, then writes it. <paramref name="done"/> runs on the main thread.</summary>
    public static void Export(Action<TagBackupResult> done)
    {
        if (NumberAliases.Count == 0)
        {
            done(new TagBackupResult(TagBackupOutcome.Empty, 0));
            return;
        }

        void OnPicked(AndroidUri? uri)
        {
            MainActivity.TagsExportPicked -= OnPicked;
            if (uri is null)
            {
                done(new TagBackupResult(TagBackupOutcome.Cancelled, 0));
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
                done(new TagBackupResult(TagBackupOutcome.Failed, 0));
                return;
            }

            var intent = new Intent(Intent.ActionCreateDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType("text/plain");
            intent.PutExtra(Intent.ExtraTitle, NumberAliasFile.FileName);

            MainActivity.TagsExportPicked += OnPicked;
            activity.StartActivityForResult(intent, MainActivity.TagsExportRequestCode);
        }
        catch (Exception ex)
        {
            MainActivity.TagsExportPicked -= OnPicked;
            System.Diagnostics.Debug.WriteLine($"Opening the file picker to save the tags failed: {ex}");
            done(new TagBackupResult(TagBackupOutcome.Failed, 0));
        }
    }

    /// <summary>Asks which file to restore from, then merges its tags in. <paramref name="done"/> runs on the main thread.</summary>
    public static void Import(Action<TagBackupResult> done)
    {
        void OnPicked(AndroidUri? uri)
        {
            MainActivity.TagsImportPicked -= OnPicked;
            if (uri is null)
            {
                done(new TagBackupResult(TagBackupOutcome.Cancelled, 0));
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
                done(new TagBackupResult(TagBackupOutcome.Failed, 0));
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
            System.Diagnostics.Debug.WriteLine($"Opening the file picker to restore the tags failed: {ex}");
            done(new TagBackupResult(TagBackupOutcome.Failed, 0));
        }
    }

    private static TagBackupResult Write(AndroidUri uri)
    {
        try
        {
            var all = NumberAliases.All();
            var bytes = new UTF8Encoding(false).GetBytes(NumberAliasFile.Write(all));

            // "wt" truncates: saving over an older, longer file must not leave its tail behind.
            using var output = Platform.AppContext.ContentResolver?.OpenOutputStream(uri, "wt");
            if (output is null)
                return new TagBackupResult(TagBackupOutcome.Failed, 0);

            output.Write(bytes, 0, bytes.Length);
            output.Flush();
            return new TagBackupResult(TagBackupOutcome.Done, all.Count);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Saving the tags failed: {ex}");
            return new TagBackupResult(TagBackupOutcome.Failed, 0);
        }
    }

    private static TagBackupResult Read(AndroidUri uri)
    {
        try
        {
            using var input = Platform.AppContext.ContentResolver?.OpenInputStream(uri);
            if (input is null)
                return new TagBackupResult(TagBackupOutcome.Failed, 0);

            using var reader = new StreamReader(input, Encoding.UTF8);
            var buffer = new char[MaxFileChars + 1];
            var read = reader.ReadBlock(buffer, 0, buffer.Length);
            if (read > MaxFileChars)
                return new TagBackupResult(TagBackupOutcome.Failed, 0);

            var tags = NumberAliasFile.Parse(new string(buffer, 0, read));
            if (tags.Count == 0)
                return new TagBackupResult(TagBackupOutcome.Empty, 0);

            return new TagBackupResult(TagBackupOutcome.Done, NumberAliases.Merge(tags));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Restoring the tags failed: {ex}");
            return new TagBackupResult(TagBackupOutcome.Failed, 0);
        }
    }
}
