using Avalonia.Controls;
using PayamYar.App.Ui;
using PayamYar.App.ViewModels;

namespace PayamYar.App.Controls;

public partial class ContactChip : UserControl
{
    public ContactChip()
    {
        InitializeComponent();
    }

    /// <summary>The number as it was picked out of the message.</summary>
    public string Number { get; private set; } = string.Empty;

    public void Show(string name, string number)
    {
        Number = number;
        ContactName.Text = name;
        var icon = IconCatalog.Find(ThreadItem.DetectIcon(name, number));
        ContactIcon.Data = icon;
        ContactIcon.IsVisible = icon is not null;
        ContactInitials.Text = ThreadItem.GenerateInitials(name);
        ContactInitials.IsVisible = icon is null;
    }
}
