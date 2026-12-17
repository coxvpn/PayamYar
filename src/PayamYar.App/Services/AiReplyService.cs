using System.Net;
using System.Text;
using System.Text.Json;

namespace PayamYar.App.Services;

/// <summary>Why an AI suggestion failed, so the chat can show the right message.</summary>
public enum AiReplyError
{
    None,
    NotConfigured,
    Network,
    Quota,
    BadKey,
    Empty,
    Other,
}

/// <summary>
/// Three suggested replies from Gemini, in the user's own style, from the last messages of the
/// conversation. Called only on an explicit ✨ tap; the result goes into the compose box for
/// editing and is never sent by itself. JSON is built by hand and read with JsonDocument so
/// nothing here needs reflection under Native AOT.
/// </summary>
public static class AiReplyService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(45) };

    /// <summary>Actual failure detail (HTTP status + Gemini's error message) for the toast.</summary>
    public static string? LastErrorDetail { get; private set; }

    /// <param name="history">Recent messages oldest-first, already labelled مشتری/من.</param>
    /// <param name="draft">What the user has typed so far, if anything.</param>
    public static async Task<(IReadOnlyList<string> Texts, AiReplyError Error)> SuggestAsync(
        IReadOnlyList<string> history, string draft, CancellationToken cancellationToken = default)
    {
        LastErrorDetail = null;
        if (!AiReplySettings.IsConfigured)
            return ([], AiReplyError.NotConfigured);

        // A Gemini key is ~39 characters (AIza…; newer auth keys are longer). A much shorter
        // value is some other key pasted by mistake — say so instead of a generic failure.
        var key = AiReplySettings.ApiKey.Trim();
        if (key.Length < 30)
        {
            LastErrorDetail = $"key looks wrong: {key.Length} characters, a Gemini key is about 39";
            return ([], AiReplyError.BadKey);
        }

        var prompt = BuildPrompt(history, draft, AiReplySettings.Style);
        var body = "{\"contents\":[{\"parts\":[{\"text\":" + JsonString(prompt) + "}]}],"
            + "\"generationConfig\":{\"temperature\":0.7,\"maxOutputTokens\":512}}";

        try
        {
            var model = AiReplySettings.Model;
            var (status, json) = await GenerateAsync(model, key, body, cancellationToken);
            if (status == 404)
            {
                // Model retired/unavailable for this key: ask the API what this key can call,
                // pick an available flash model and retry once, remembering it for next time.
                var fallback = await PickAvailableModelAsync(key, model, cancellationToken);
                if (fallback is not null)
                {
                    var retry = await GenerateAsync(fallback, key, body, cancellationToken);
                    if (retry.Status is >= 200 and < 300)
                    {
                        AiReplySettings.Model = fallback;
                        status = retry.Status;
                        json = retry.Json;
                    }
                    else
                    {
                        LastErrorDetail = DescribeApiError(status, json)
                            + $"\nFallback {fallback}: " + DescribeApiError(retry.Status, retry.Json);
                        return ([], AiReplyError.Other);
                    }
                }
            }

            if (status is < 200 or >= 300)
            {
                LastErrorDetail = DescribeApiError(status, json) + $"\nModel: {AiReplySettings.Model}";
                return ([], status switch
                {
                    429 => AiReplyError.Quota,
                    400 or 401 or 403 => AiReplyError.BadKey,
                    _ => AiReplyError.Other,
                });
            }

            var texts = ParseSuggestions(ExtractText(json));
            return texts.Count == 0 ? ([], AiReplyError.Empty) : (texts, AiReplyError.None);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LastErrorDetail = "timeout";
            return ([], AiReplyError.Network);
        }
        catch (HttpRequestException ex)
        {
            LastErrorDetail = ex.Message;
            return ([], AiReplyError.Network);
        }
        catch (Exception ex)
        {
            LastErrorDetail = ex.Message;
            return ([], AiReplyError.Other);
        }
    }


    // Key as query param, not x-goog-api-key header: new AQ. keys 404 on generateContent
    // with the header but work with ?key=.
    private static async Task<(int Status, string Json)> GenerateAsync(
        string model, string key, string body, CancellationToken ct)
    {
        var name = model.StartsWith("models/", StringComparison.Ordinal) ? model[7..] : model;
        var url = "https://generativelanguage.googleapis.com/v1beta/models/"
            + Uri.EscapeDataString(name) + ":generateContent?key=" + Uri.EscapeDataString(key);
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await Http.SendAsync(request, ct);
        return ((int)response.StatusCode, await response.Content.ReadAsStringAsync(ct));
    }

    private static async Task<string?> PickAvailableModelAsync(string key, string tried, CancellationToken ct)
    {
        try
        {
            var url = "https://generativelanguage.googleapis.com/v1beta/models?pageSize=1000&key="
                + Uri.EscapeDataString(key);
            using var response = await Http.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
                return null;
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            if (!doc.RootElement.TryGetProperty("models", out var models))
                return null;
            var names = new List<string>();
            foreach (var m in models.EnumerateArray())
            {
                if (!m.TryGetProperty("name", out var n) || n.GetString() is not { } full)
                    continue;
                var methods = m.TryGetProperty("supportedGenerationMethods", out var sm)
                    ? sm.EnumerateArray().Select(x => x.GetString()).ToList() : [];
                if (!methods.Contains("generateContent"))
                    continue;
                var shortName = full.StartsWith("models/") ? full[7..] : full;
                if (shortName.Contains("flash") && !shortName.Contains("image")
                    && !shortName.Contains("tts") && !shortName.StartsWith("gemini-2.")
                    && !shortName.StartsWith("gemini-1.") && shortName != tried)
                    names.Add(shortName);
            }
            string[] preferred = ["gemini-flash-lite-latest", "gemini-3.5-flash-lite",
                "gemini-flash-latest", "gemini-3.6-flash", "gemini-3.5-flash"];
            return preferred.FirstOrDefault(names.Contains) ?? names.FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    /// <summary>"HTTP 400: API key not valid…" — Gemini's own error.message when present.</summary>
    private static string DescribeApiError(int status, string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("error", out var error))
            {
                var message = error.TryGetProperty("message", out var m) ? m.GetString() : null;
                var code = error.TryGetProperty("status", out var s) ? s.GetString() : null;
                var detail = string.Join(" ", new[] { code, message }
                    .Where(x => !string.IsNullOrWhiteSpace(x)));
                
                if (detail.Length > 0)
                    return $"HTTP {status}: {detail}";
            }
        }
        catch (JsonException)
        {
            // Not JSON (proxy/block page): fall through to the status alone.
        }

        return $"HTTP {status}";
    }


    /// <summary>Splits the model's answer into up to three distinct suggestions.</summary>
    private static IReadOnlyList<string> ParseSuggestions(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return [];
        var parts = raw.Split(["\n---\n", "\r\n---\r\n", "\n---", "---\n"],
            StringSplitOptions.RemoveEmptyEntries);
        var result = new List<string>();
        foreach (var part in parts)
        {
            var text = part.Trim().Trim('"').Trim();
            // Strip a leading list number if the model added one despite instructions.
            var i = 0;
            while (i < text.Length && (char.IsDigit(text[i]) || text[i] is '.' or ')' or '-' or ' '))
                i++;
            if (i > 0 && i < text.Length && char.IsDigit(text[0]))
                text = text[i..].Trim();
            if (text.Length > 0 && !result.Contains(text))
                result.Add(text);
            if (result.Count == 3)
                break;
        }
        return result;
    }

    private static string BuildPrompt(IReadOnlyList<string> history, string draft, string style)
    {
        var sb = new StringBuilder();
        sb.AppendLine("تو دستیار نوشتن پیامک یک فروشنده‌ای. متن گفتگوی زیر بین «مشتری» و «من» (فروشنده) است.");
        sb.AppendLine("دقیقاً سه پیام پاسخ پیشنهادی متفاوت بنویس که «من» برای مشتری بفرستم؛ هر سه در همان لحن خودم ولی با بیان و زاویه متفاوت (مثلاً یکی کوتاه، یکی کامل‌تر، یکی گرم‌تر):");
        sb.AppendLine("- هر پیشنهاد را فقط با یک خط جدا کن که دقیقاً سه خط تیره باشد: ---");
        sb.AppendLine("- به همان زبان و لحن و سبک پیام‌های قبلی «من» در همین گفتگو بنویس؛ کوتاه و پیامکی، مثل خودم.");
        sb.AppendLine("- فقط متن سه پیام را بنویس؛ بدون شماره، بدون توضیح، بدون مقدمه، بدون گیومه.");
        sb.AppendLine("- قیمت، تعهد یا قولی که در گفتگو نیامده از خودت نساز؛ اگر لازم بود کلی و بدون عدد جواب بده.");
        if (!string.IsNullOrWhiteSpace(style))
            sb.AppendLine("- دستور سبک من: " + style.Trim());
        sb.AppendLine();
        sb.AppendLine("گفتگو:");
        foreach (var line in history)
            sb.AppendLine(line);
        if (!string.IsNullOrWhiteSpace(draft))
        {
            sb.AppendLine();
            sb.AppendLine("پیش‌نویسی که خودم شروع کرده‌ام (کاملش کن یا بهترش کن):");
            sb.AppendLine(draft.Trim());
        }
        return sb.ToString();
    }

    private static string? ExtractText(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("candidates", out var candidates)
            || candidates.ValueKind != JsonValueKind.Array
            || candidates.GetArrayLength() == 0)
            return null;
        var first = candidates[0];
        if (!first.TryGetProperty("content", out var content)
            || !content.TryGetProperty("parts", out var parts)
            || parts.ValueKind != JsonValueKind.Array)
            return null;
        var sb = new StringBuilder();
        foreach (var part in parts.EnumerateArray())
        {
            if (part.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                sb.Append(text.GetString());
        }
        return sb.Length > 0 ? sb.ToString() : null;
    }

    private static string JsonString(string value)
    {
        var sb = new StringBuilder(value.Length + 2);
        sb.Append('"');
        foreach (var c in value)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < ' ')
                        sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else
                        sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }
}
