namespace PayamYar.App.Services;

/// <summary>
/// AI reply suggestion settings (Settings → AI suggestion). Off until the
/// user turns it on and enters his own Gemini API key. The key is a secret: it lives only in
/// these preferences on this phone and is deliberately not part of the backup file
/// (see <see cref="BackupData"/>, which never reads it). Nothing is sent anywhere until the
/// user taps the ✨ button in a chat.
/// </summary>
public static class AiReplySettings
{
    private const string EnabledKey = "ai_reply_enabled_v1";
    private const string ApiKeyKey = "ai_reply_api_key_v1";
    private const string ModelKey = "ai_reply_model_v1";
    private const string StyleKey = "ai_reply_style_v1";

    public const string DefaultModel = "gemini-flash-lite-latest";

    public static bool Enabled
    {
        get => Preferences.Default.Get(EnabledKey, false);
        set => Preferences.Default.Set(EnabledKey, value);
    }

    /// <summary>The user's own Gemini API key from Google AI Studio.</summary>
    public static string ApiKey
    {
        // Cleaned on save and on read: a key pasted from a messenger can carry spaces,
        // newlines or invisible characters that make Gemini reject it.
        get => Clean(Preferences.Default.Get(ApiKeyKey, string.Empty));
        set => Preferences.Default.Set(ApiKeyKey, Clean(value));
    }

    public static string Model
    {
        get
        {
            var model = Clean(Preferences.Default.Get(ModelKey, DefaultModel));
            // 2.x models retired for new keys (404); migrate stored values to the alias.
            if (model.Length == 0 || model.StartsWith("gemini-2.", StringComparison.OrdinalIgnoreCase)
                || model.StartsWith("gemini-1.", StringComparison.OrdinalIgnoreCase))
                return DefaultModel;
            return model;
        }
        set => Preferences.Default.Set(ModelKey, Clean(value));
    }

    /// <summary>Optional extra instruction about tone/style, added to the prompt.</summary>
    public static string Style
    {
        get => Preferences.Default.Get(StyleKey, string.Empty);
        set => Preferences.Default.Set(StyleKey, value.Trim());
    }

    // Strips whitespace and invisible characters a pasted key/model can carry.
    internal static string Clean(string value) =>
        new(value.Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c) && c != '\u200c' && c != '\u200d' && c != '\ufeff').ToArray());

    public static bool IsConfigured => Enabled && ApiKey.Length > 0;
}
