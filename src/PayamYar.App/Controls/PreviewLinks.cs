using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using PayamYar.Core.Services;

namespace PayamYar.App.Controls;

/// <summary>
/// <c>ctrl:PreviewLinks.Text="{Binding Preview}"</c>: the one-line preview of an inbox row, with each phone number in it
/// underlined. The row cannot be hit-tested (taps are handled once, on the list), so the page asks <see cref="LinkAt"/>
/// whether a tap landed on a number.
/// </summary>
public static class PreviewLinks
{
    // A tap on the row must still mostly open the chat: only a tap right on the number counts.
    private const double TouchSlop = 8;

    public static readonly AttachedProperty<string?> TextProperty =
        AvaloniaProperty.RegisterAttached<TextBlock, string?>("Text", typeof(PreviewLinks));

    private static readonly AttachedProperty<LinkSpan[]?> SpansProperty =
        AvaloniaProperty.RegisterAttached<TextBlock, LinkSpan[]?>("Spans", typeof(PreviewLinks));

    // The text as drawn (with the marks of BidiMarks), which the spans are offsets in.
    private static readonly AttachedProperty<string?> ShownProperty =
        AvaloniaProperty.RegisterAttached<TextBlock, string?>("Shown", typeof(PreviewLinks));

    static PreviewLinks()
    {
        TextProperty.Changed.AddClassHandler<TextBlock>(static (block, e) => Apply(block, e.NewValue as string));
    }

    public static string? GetText(TextBlock block) => block.GetValue(TextProperty);

    public static void SetText(TextBlock block, string? value) => block.SetValue(TextProperty, value);

    /// <summary>True for a text block that shows a preview built here.</summary>
    public static bool IsPreview(TextBlock block) => block.IsSet(TextProperty);

    /// <summary>The phone number under a point of the block (a finger lands near, not on, the letters), if any.</summary>
    public static (string Shown, string Target, LinkKind Kind, Rect Bounds)? LinkAt(TextBlock block, Point point)
    {
        var text = block.GetValue(ShownProperty);
        if (text is null || block.GetValue(SpansProperty) is not { Length: > 0 } spans)
            return null;

        var layout = block.TextLayout;
        (string, string, LinkKind, Rect)? best = null;
        var bestDistance = TouchSlop * TouchSlop;
        foreach (var span in spans)
        {
            foreach (var rect in layout.HitTestTextRange(span.Start, span.Length))
            {
                var dx = Math.Max(Math.Max(rect.Left - point.X, point.X - rect.Right), 0);
                var dy = Math.Max(Math.Max(rect.Top - point.Y, point.Y - rect.Bottom), 0);
                var distance = dx * dx + dy * dy;
                if (distance > bestDistance)
                    continue;

                bestDistance = distance;
                best = (text.Substring(span.Start, span.Length), TextLinker.Target(text, span), span.Kind, rect);
            }
        }

        return best;
    }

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

        if (string.IsNullOrEmpty(text))
        {
            block.SetValue(SpansProperty, null);
            block.SetValue(ShownProperty, null);
            Ui.TextDirection.ApplyToInlines(block);
            return;
        }

        text = BidiMarks.Mark(text);
        block.SetValue(ShownProperty, text);

        // Only phone numbers: a link, an amount or a one-time code in a preview stays plain text.
        var phones = TextLinker.Find(text)?.Where(span => span.Kind == LinkKind.Phone).ToArray();
        block.SetValue(SpansProperty, phones is { Length: > 0 } ? phones : null);

        var built = new List<Inline>();
        var position = 0;
        foreach (var span in phones ?? [])
        {
            if (span.Start > position)
                built.Add(new Run(text[position..span.Start]));

            built.Add(new Run(text.Substring(span.Start, span.Length)) { TextDecorations = TextDecorations.Underline });
            position = span.End;
        }

        if (position < text.Length)
            built.Add(new Run(text[position..]));

        inlines.AddRange(built);
        Ui.TextDirection.ApplyToInlines(block);
    }
}
