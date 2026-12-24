using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using PayamYar.Core.Services;

namespace PayamYar.App.Controls;

/// <summary>
/// <c>ctrl:PreviewLinks.Text="{Binding Preview}"</c>: the one-line preview of an inbox row. It is plain text: nothing
/// in it can be tapped (a tap on a row opens the chat), and a hyphenated number is kept whole with <see cref="BidiMarks"/>.
/// Numbers can be called, shared and copied once the chat is open.
/// </summary>
public static class PreviewLinks
{
    public static readonly AttachedProperty<string?> TextProperty =
        AvaloniaProperty.RegisterAttached<TextBlock, string?>("Text", typeof(PreviewLinks));

    static PreviewLinks()
    {
        TextProperty.Changed.AddClassHandler<TextBlock>(static (block, e) => Apply(block, e.NewValue as string));
    }

    public static string? GetText(TextBlock block) => block.GetValue(TextProperty);

    public static void SetText(TextBlock block, string? value) => block.SetValue(TextProperty, value);

    private static void Apply(TextBlock block, string? text)
    {
        var inlines = block.Inlines;
        if (inlines is null)
        {
            inlines = [];
            block.Inlines = inlines;
        }
        else
        {
            inlines.Clear();
        }

        if (!string.IsNullOrEmpty(text))
            inlines.Add(new Run(BidiMarks.Mark(text)));

        Ui.TextDirection.ApplyToInlines(block);
        // A recycled row keeps the previous preview's measured size unless told to measure again:
        // without this some rows stayed one line tall (name squeezed out) until scrolling forced a relayout.
        block.InvalidateMeasure();
        block.InvalidateVisual();
    }
}
