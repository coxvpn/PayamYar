using PayamYar.App.Localization;

namespace PayamYar.App.Services;

/// <summary>
/// The five ready-made replies offered with a message's reactions. The user can rewrite each one; a slot left blank
/// goes back to the built-in text, so there are always five.
/// </summary>
public static class QuickReplies
{
    public const int Count = 5;
    public const int MaxLength = 80;

    private const string StoreKey = "quick_replies_v1";
    private const char Separator = '\n';

    private static readonly object Gate = new();

    /// <summary>The five replies as they are now.</summary>
    public static IReadOnlyList<string> All()
    {
        var saved = Read();
        return Enumerable.Range(0, Count).Select(i => saved[i].Length > 0 ? saved[i] : Default(i)).ToList();
    }

    public static string Default(int index) => LocalizationManager.Instance[$"QuickReply_{index + 1}"];

    /// <summary>Sets reply <paramref name="index"/>; a blank text brings back the built-in one.</summary>
    public static void Set(int index, string? text)
    {
        if (index is < 0 or >= Count)
            return;

        var flat = (text ?? string.Empty).Replace('\r', ' ').Replace(Separator, ' ').Trim();
        if (flat.Length > MaxLength)
            flat = flat[..MaxLength].TrimEnd();

        lock (Gate)
        {
            var saved = Read();
            saved[index] = flat;
            Write(saved);
        }
    }

    public static void Reset()
    {
        lock (Gate)
            Write(Enumerable.Repeat(string.Empty, Count).ToArray());
    }

    private static string[] Read()
    {
        var saved = Enumerable.Repeat(string.Empty, Count).ToArray();
        try
        {
            var lines = Preferences.Default.Get<string>(StoreKey, string.Empty).Split(Separator);
            for (var i = 0; i < Math.Min(Count, lines.Length); i++)
                saved[i] = lines[i].Trim();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Reading the quick replies failed: {ex}");
        }

        return saved;
    }

    private static void Write(string[] saved)
    {
        try
        {
            if (saved.All(s => s.Length == 0))
                Preferences.Default.Remove(StoreKey);
            else
                Preferences.Default.Set(StoreKey, string.Join(Separator, saved));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Saving the quick replies failed: {ex}");
        }
    }
}
