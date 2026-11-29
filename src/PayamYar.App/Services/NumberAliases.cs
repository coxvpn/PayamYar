using PayamYar.Core.Services;

namespace PayamYar.App.Services;

/// <summary>
/// Names the user gave to numbers inside this app. They never touch the phone's address book: a number with an
/// alias is shown by that name in the inbox, the chat, the profile and the notifications, while the address book
/// (and so the "saved contact" logic, e.g. for spam) stays exactly as it was.
/// </summary>
public static class NumberAliases
{
    public const int MaxNameLength = 40;

    private const string StoreKey = "number_aliases_v1";
    private const char EntrySeparator = '\n';
    private const char FieldSeparator = '\t';

    private static readonly object Gate = new();
    private static Dictionary<string, string>? _cache;

    /// <summary>The alias of <paramref name="address"/>, or null when it has none.</summary>
    public static string? Get(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
            return null;

        var key = PhoneNumberNormalizer.ToLookupKey(address);
        if (key.Length == 0)
            return null;

        lock (Gate)
            return Load().TryGetValue(key, out var name) ? name : null;
    }

    public static int Count
    {
        get
        {
            lock (Gate)
                return Load().Count;
        }
    }

    /// <summary>Adds the given tags (number key, tag) in one write; a number that has one already takes the new tag. Returns how many were taken.</summary>
    public static int Merge(IEnumerable<KeyValuePair<string, string>> tags)
    {
        var taken = 0;
        lock (Gate)
        {
            var map = Load();
            foreach (var (number, tag) in tags)
            {
                var key = Clean(PhoneNumberNormalizer.ToLookupKey(number), int.MaxValue);
                var name = Clean(tag, MaxNameLength);
                if (key.Length == 0 || name.Length == 0)
                    continue;

                map[key] = name;
                taken++;
            }

            if (taken > 0)
                Save(map);
        }

        return taken;
    }

    /// <summary>Every alias, by the number's lookup key (the same key the address-book map uses).</summary>
    public static IReadOnlyDictionary<string, string> All()
    {
        lock (Gate)
            return new Dictionary<string, string>(Load(), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Gives <paramref name="address"/> the alias <paramref name="name"/>; a blank name removes it.</summary>
    public static void Set(string address, string? name)
    {
        var key = Clean(PhoneNumberNormalizer.ToLookupKey(address), int.MaxValue);
        if (key.Length == 0)
            return;

        var cleaned = Clean(name, MaxNameLength);
        lock (Gate)
        {
            var map = Load();
            if (cleaned.Length == 0)
            {
                if (!map.Remove(key))
                    return;
            }
            else
            {
                map[key] = cleaned;
            }

            Save(map);
        }
    }

    public static void Remove(string address) => Set(address, null);

    private static string Clean(string? text, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var flat = text.Replace(FieldSeparator, ' ').Replace('\r', ' ').Replace(EntrySeparator, ' ').Trim();
        return flat.Length > maxLength ? flat[..maxLength].TrimEnd() : flat;
    }

    private static Dictionary<string, string> Load()
    {
        if (_cache is not null)
            return _cache;

        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var raw = Preferences.Default.Get<string>(StoreKey, string.Empty);
            foreach (var line in raw.Split(EntrySeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var split = line.IndexOf(FieldSeparator);
                if (split <= 0 || split == line.Length - 1)
                    continue;

                map[line[..split]] = line[(split + 1)..];
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Reading the number aliases failed: {ex}");
        }

        _cache = map;
        return map;
    }

    private static void Save(Dictionary<string, string> map)
    {
        try
        {
            if (map.Count == 0)
                Preferences.Default.Remove(StoreKey);
            else
                Preferences.Default.Set(StoreKey, string.Join(EntrySeparator, map.Select(p => p.Key + FieldSeparator + p.Value)));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Saving the number aliases failed: {ex}");
        }
    }
}
