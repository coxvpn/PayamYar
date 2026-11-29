using System.Text;

namespace PayamYar.Core.Services;

/// <summary>
/// The text file the user's tags are exported to and restored from: one tag per line, the number, a tab, the tag.
/// Lines starting with "#" and blank lines are ignored, so the file can be edited by hand.
/// </summary>
public static class NumberAliasFile
{
    public const string FileName = "payamyar-tags.txt";

    private const string Header = "# PayamYar tags. One per line: number, a tab, then the tag.";

    public static string Write(IEnumerable<KeyValuePair<string, string>> tags)
    {
        var text = new StringBuilder();
        text.Append(Header).Append('\n');
        foreach (var (number, tag) in tags.OrderBy(t => t.Key, StringComparer.Ordinal))
            text.Append(number).Append('\t').Append(tag).Append('\n');
        return text.ToString();
    }

    /// <summary>The tags in the file by number lookup key; lines that are not a number and a tag are skipped.</summary>
    public static IReadOnlyList<KeyValuePair<string, string>> Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];

        var tags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in text.TrimStart('\uFEFF').Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#'))
                continue;

            var tab = line.IndexOf('\t');
            if (tab <= 0)
                continue;

            var key = PhoneNumberNormalizer.ToLookupKey(line[..tab]);
            var tag = line[(tab + 1)..].Trim();
            if (key.Length == 0 || tag.Length == 0)
                continue;

            tags[key] = tag;
        }

        return tags.ToList();
    }
}
