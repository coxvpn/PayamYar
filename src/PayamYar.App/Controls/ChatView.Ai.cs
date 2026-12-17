using Avalonia.Input;
using PayamYar.App.Localization;
using PayamYar.App.Services;
using PayamYar.App.Ui;

namespace PayamYar.App.Controls;

// AI reply suggestion: the ✨ button beside the compose box sends the last
// messages of this conversation to Gemini only when tapped, and puts the suggested reply in
// the box for editing. It never sends a message by itself.
public partial class ChatView
{
    private bool _aiBusy;

    private void RefreshAiButton() => AiButton.IsVisible = AiReplySettings.Enabled;

    private async void OnAiTapped(object? sender, TappedEventArgs e)
    {
        if (_aiBusy || Vm is not { } vm)
            return;

        var loc = LocalizationManager.Instance;
        if (!AiReplySettings.IsConfigured)
        {
            Toast.Show(loc["Chat_AiNotConfigured"]);
            return;
        }

        var history = vm.Messages
            .Where(m => !string.IsNullOrWhiteSpace(m.RawBody))
            .TakeLast(15)
            .Select(m => (m.IsOutgoing ? "من: " : "مشتری: ") + m.RawBody.Trim())
            .ToList();
        if (history.Count == 0)
        {
            Toast.Show(loc["Chat_AiNoHistory"]);
            return;
        }

        _aiBusy = true;
        AiButtonLabel.Text = "…";
        AiButton.Opacity = 0.5;
        try
        {
            var (text, error) = await AiReplyService.SuggestAsync(history, vm.Draft ?? string.Empty);
            if (text is not null)
            {
                vm.Draft = text;
                MessageEntry.Focus();
                MessageEntry.CaretIndex = text.Length;
            }
            else
            {
                await Dialogs.AlertAsync(loc[error switch
                {
                    AiReplyError.NotConfigured => "Chat_AiNotConfigured",
                    AiReplyError.Network => "Chat_AiNetwork",
                    AiReplyError.Quota => "Chat_AiQuota",
                    AiReplyError.BadKey => "Chat_AiBadKey",
                    AiReplyError.Empty => "Chat_AiEmpty",
                    _ => "Chat_AiFailed",
                }], AiReplyService.LastErrorDetail ?? string.Empty, "OK");
            }
        }
        finally
        {
            _aiBusy = false;
            AiButtonLabel.Text = "✨";
            AiButton.Opacity = 1;
        }
    }
}
