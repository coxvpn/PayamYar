using Avalonia.Interactivity;
using PayamYar.App.Services;

namespace PayamYar.App.Controls.Settings;

public partial class CodesSettingsScreen : SettingsScreen
{
    private bool _binding;

    public CodesSettingsScreen()
    {
        InitializeComponent();
    }

    public override void OnShown()
    {
        _binding = true;
        AutoCopySwitch.IsChecked = AppPreferences.AutoCopyDynamicPassword;
        AutoDeleteSwitch.IsChecked = AppPreferences.AutoDeleteCodes;
        _binding = false;
    }

    private void OnAutoCopyToggled(object? sender, RoutedEventArgs e)
    {
        if (!_binding)
            AppPreferences.AutoCopyDynamicPassword = AutoCopySwitch.IsChecked == true;
    }

    private void OnAutoDeleteToggled(object? sender, RoutedEventArgs e)
    {
        if (!_binding)
            AppPreferences.AutoDeleteCodes = AutoDeleteSwitch.IsChecked == true;
    }
}
