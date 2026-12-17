using Avalonia.Controls;
using Avalonia.Interactivity;
using PayamYar.App.Services;

namespace PayamYar.App.Controls.Settings;

/// <summary>
/// Settings for the AI reply suggestion: the switch, the user's own Gemini
/// API key, the model name and an optional style instruction. Everything saves as it is typed.
/// </summary>
public partial class AiSettingsScreen : SettingsScreen
{
    private bool _binding;

    public AiSettingsScreen()
    {
        InitializeComponent();
    }

    public override void OnShown()
    {
        _binding = true;
        EnabledSwitch.IsChecked = AiReplySettings.Enabled;
        KeyBox.Text = AiReplySettings.ApiKey;
        ModelBox.Text = AiReplySettings.Model;
        StyleBox.Text = AiReplySettings.Style;
        _binding = false;
    }

    private void OnEnabledToggled(object? sender, RoutedEventArgs e)
    {
        if (!_binding)
            AiReplySettings.Enabled = EnabledSwitch.IsChecked == true;
    }

    private void OnKeyChanged(object? sender, TextChangedEventArgs e)
    {
        if (!_binding)
            AiReplySettings.ApiKey = KeyBox.Text ?? string.Empty;
    }

    private void OnModelChanged(object? sender, TextChangedEventArgs e)
    {
        if (!_binding)
            AiReplySettings.Model = ModelBox.Text ?? string.Empty;
    }

    private void OnStyleChanged(object? sender, TextChangedEventArgs e)
    {
        if (!_binding)
            AiReplySettings.Style = StyleBox.Text ?? string.Empty;
    }
}
