using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PayamYar.App.Controls;

/// <summary>
/// A border whose thickness is a single number. The search outline of a message bubble changes between 0, 1.5 and 3
/// through a binding, and a binding cannot turn a number into a <see cref="Thickness"/>.
/// <para>
/// It also draws the small tail on the last bubble of a run of messages (see <see cref="TailSide"/>), in the bubble's
/// own background, outside its bounds. Sides are logical, so the tail is on the side the page's direction puts it.
/// </para>
/// </summary>
internal sealed class BubbleBorder : Border
{
    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<BubbleBorder, double>(nameof(StrokeThickness));

    public static readonly StyledProperty<BubbleTailSide> TailSideProperty =
        AvaloniaProperty.Register<BubbleBorder, BubbleTailSide>(nameof(TailSide));

    static BubbleBorder()
    {
        StrokeThicknessProperty.Changed.AddClassHandler<BubbleBorder>((border, e) =>
            border.BorderThickness = new Thickness(e.GetNewValue<double>()));
        AffectsRender<BubbleBorder>(TailSideProperty);
    }

    public double StrokeThickness
    {
        get => GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    public BubbleTailSide TailSide
    {
        get => GetValue(TailSideProperty);
        set => SetValue(TailSideProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(Border);

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (TailSide == BubbleTailSide.None || Background is not { } brush)
            return;

        // A swoosh at the bottom corner on the bubble's own edge: it starts inside the bubble, so the two join.
        var width = Bounds.Width;
        var height = Bounds.Height;
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            if (TailSide == BubbleTailSide.Start)
            {
                ctx.BeginFigure(new Point(10, height), true);
                ctx.LineTo(new Point(-6, height));
                ctx.QuadraticBezierTo(new Point(-1, height - 1), new Point(0, height - 9));
            }
            else
            {
                ctx.BeginFigure(new Point(width - 10, height), true);
                ctx.LineTo(new Point(width + 6, height));
                ctx.QuadraticBezierTo(new Point(width + 1, height - 1), new Point(width, height - 9));
            }

            ctx.EndFigure(true);
        }

        context.DrawGeometry(brush, null, geometry);
    }
}
