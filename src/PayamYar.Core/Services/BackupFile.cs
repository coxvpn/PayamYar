using System.Text;
using System.Text.Json;
using System.Text.Encodings.Web;

namespace PayamYar.Core.Services;

/// <summary>
/// What a backup holds: the user's tags, the senders they trusted or blocked, and a few settings. A setting that is
/// null was not in the file and is left as it is on restore. Messages, pins and folders are not here: those are tied
/// to this phone's own conversation ids.
/// </summary>
public sealed class BackupContent
{
    public List<KeyValuePair<string, string>> Tags { get; set; } = [];

    public List<string> TrustedSenders { get; set; } = [];

    public List<string> BlockedSenders { get; set; } = [];

    public bool? SpamEnabled { get; set; }

    public float? SpamThreshold { get; set; }

    public int? SpamRetentionDays { get; set; }

    /// <summary>The ready-made replies by position; a blank one is the built-in text, which is not saved.</summary>
    public List<string> QuickReplies { get; set; } = [];

    public bool? AutoCopyDynamicPassword { get; set; }

    public bool? AutoDeleteCodes { get; set; }

    /// <summary>Tags, senders and custom replies, counted together.</summary>
    public int ItemCount => Tags.Count + TrustedSenders.Count + BlockedSenders.Count + QuickReplies.Count(r => !string.IsNullOrWhiteSpace(r));

    /// <summary>False for a file with nothing in it that a restore would use.</summary>
    public bool HasAnything =>
        ItemCount > 0 || SpamEnabled is not null || SpamThreshold is not null || SpamRetentionDays is not null
        || AutoCopyDynamicPassword is not null || AutoDeleteCodes is not null;
}

/// <summary>
/// The one file the backup is saved to and restored from: JSON, with a version so it can grow. The old tags file (one
/// "number, tab, tag" per line) is still read, so a backup made before this one is not wasted.
/// </summary>
public static class BackupFile
{
    public const string FileName = "payamyar-backup.json";

    public const int Version = 1;

    private const int MaxEntries = 20_000;
    private const int MaxSenderLength = 64;
    private const int MaxReplyLength = 200;

    public static string Write(BackupContent content)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            json.WriteStartObject();
            json.WriteString("app", "PayamYar");
            json.WriteNumber("version", Version);

            json.WriteStartArray("tags");
            foreach (var (number, tag) in content.Tags.OrderBy(t => t.Key, StringComparer.Ordinal))
            {
                json.WriteStartObject();
                json.WriteString("number", number);
                json.WriteString("tag", tag);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            WriteStrings(json, "trustedSenders", content.TrustedSenders);
            WriteStrings(json, "blockedSenders", content.BlockedSenders);

            json.WriteStartObject("spam");
            if (content.SpamEnabled is { } enabled)
                json.WriteBoolean("enabled", enabled);
            if (content.SpamThreshold is { } threshold)
                json.WriteNumber("threshold", threshold);
            if (content.SpamRetentionDays is { } days)
                json.WriteNumber("retentionDays", days);
            json.WriteEndObject();

            WriteStrings(json, "quickReplies", content.QuickReplies);

            json.WriteStartObject("codes");
            if (content.AutoCopyDynamicPassword is { } copy)
                json.WriteBoolean("autoCopyDynamicPassword", copy);
            if (content.AutoDeleteCodes is { } delete)
                json.WriteBoolean("autoDeleteCodes", delete);
            json.WriteEndObject();

            json.WriteEndObject();
        }

        return new UTF8Encoding(false).GetString(stream.ToArray());
    }

    /// <summary>The content of a backup file, or of an old tags file; empty (<see cref="BackupContent.HasAnything"/> false) when it is neither.</summary>
    public static BackupContent Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return new BackupContent();

        var trimmed = text.TrimStart('\uFEFF').TrimStart();
        if (!trimmed.StartsWith('{'))
            return new BackupContent { Tags = NumberAliasFile.Parse(text).ToList() };

        try
        {
            using var document = JsonDocument.Parse(trimmed, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new BackupContent();

            var content = new BackupContent
            {
                Tags = ReadTags(root),
                TrustedSenders = ReadStrings(root, "trustedSenders", MaxSenderLength),
                BlockedSenders = ReadStrings(root, "blockedSenders", MaxSenderLength),
                QuickReplies = ReadStrings(root, "quickReplies", MaxReplyLength, keepBlank: true)
            };

            if (root.TryGetProperty("spam", out var spam) && spam.ValueKind == JsonValueKind.Object)
            {
                content.SpamEnabled = ReadBool(spam, "enabled");
                if (spam.TryGetProperty("threshold", out var threshold) && threshold.ValueKind == JsonValueKind.Number && threshold.TryGetSingle(out var value))
                    content.SpamThreshold = Math.Clamp(value, 0f, 1f);
                if (spam.TryGetProperty("retentionDays", out var days) && days.ValueKind == JsonValueKind.Number && days.TryGetInt32(out var count))
                    content.SpamRetentionDays = Math.Max(1, count);
            }

            if (root.TryGetProperty("codes", out var codes) && codes.ValueKind == JsonValueKind.Object)
            {
                content.AutoCopyDynamicPassword = ReadBool(codes, "autoCopyDynamicPassword");
                content.AutoDeleteCodes = ReadBool(codes, "autoDeleteCodes");
            }

            return content;
        }
        catch (JsonException)
        {
            return new BackupContent();
        }
    }

    private static void WriteStrings(Utf8JsonWriter json, string name, IEnumerable<string> values)
    {
        json.WriteStartArray(name);
        foreach (var value in values)
            json.WriteStringValue(value);
        json.WriteEndArray();
    }

    private static List<KeyValuePair<string, string>> ReadTags(JsonElement root)
    {
        var tags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!root.TryGetProperty("tags", out var array) || array.ValueKind != JsonValueKind.Array)
            return [];

        foreach (var entry in array.EnumerateArray().Take(MaxEntries))
        {
            if (entry.ValueKind != JsonValueKind.Object
                || !entry.TryGetProperty("number", out var number) || number.ValueKind != JsonValueKind.String
                || !entry.TryGetProperty("tag", out var tag) || tag.ValueKind != JsonValueKind.String)
                continue;

            var key = PhoneNumberNormalizer.ToLookupKey(number.GetString() ?? string.Empty);
            var name = tag.GetString()?.Trim() ?? string.Empty;
            if (key.Length > 0 && name.Length > 0)
                tags[key] = name;
        }

        return tags.ToList();
    }

    private static List<string> ReadStrings(JsonElement root, string name, int maxLength, bool keepBlank = false)
    {
        var list = new List<string>();
        if (!root.TryGetProperty(name, out var array) || array.ValueKind != JsonValueKind.Array)
            return list;

        foreach (var item in array.EnumerateArray().Take(MaxEntries))
        {
            var value = item.ValueKind == JsonValueKind.String ? item.GetString()?.Trim() ?? string.Empty : string.Empty;
            if (value.Length > maxLength)
                value = value[..maxLength];
            if (value.Length > 0 || keepBlank)
                list.Add(value);
        }

        return keepBlank ? list : list.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static bool? ReadBool(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : null;
}
