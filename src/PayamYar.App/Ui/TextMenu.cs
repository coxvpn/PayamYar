using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;
using PayamYar.App.Localization;

namespace PayamYar.App.Ui;

/// <summary>
/// The cut / copy / paste bar of a text box, in the app's own look in place of the theme's desktop menu. Switched on for
/// every text box by a style (<c>ui:TextMenu.Enabled</c>). It sits above the selected text, or the caret when nothing is
/// selected, and is only moved below it when there is no room above.
/// </summary>
public static class TextMenu
{
    private static readonly TimeSpan FadeIn = TimeSpan.FromMilliseconds(120);

    public static readonly AttachedProperty<bool> EnabledProperty =
        AvaloniaProperty.RegisterAttached<TextBox, TextBox, bool>("Enabled");

    /// <summary>Something about the selected text, shown under the buttons (a contact the selected number belongs to).</summary>
    public static readonly AttachedProperty<Control?> FooterProperty =
        AvaloniaProperty.RegisterAttached<TextBox, TextBox, Control?>("Footer");

    private static readonly ConditionalWeakTable<TextBox, Bar> Bars = new();

    static TextMenu()
    {
        EnabledProperty.Changed.AddClassHandler<TextBox>((box, e) =>
        {
            if (e.GetNewValue<bool>() && !Bars.TryGetValue(box, out _))
                Bars.Add(box, new Bar(box));
        });
        FooterProperty.Changed.AddClassHandler<TextBox>((box, _) =>
        {
            if (Bars.TryGetValue(box, out var bar))
                bar.UpdateFooter();
        });
    }

    public static Control? GetFooter(TextBox box) => box.GetValue(FooterProperty);

    public static void SetFooter(TextBox box, Control? value) => box.SetValue(FooterProperty, value);

    public static bool GetEnabled(TextBox box) => box.GetValue(EnabledProperty);

    public static void SetEnabled(TextBox box, bool value) => box.SetValue(EnabledProperty, value);

    public static bool IsOpen(TextBox box) => Bars.TryGetValue(box, out var bar) && bar.IsOpen;

    public static void Close(TextBox box)
    {
        if (Bars.TryGetValue(box, out var bar))
            bar.Hide();
    }

    /// <summary>Opens the bar over a selection made in code, which the box itself never offers a menu for.</summary>
    public static void Show(TextBox box)
    {
        if (Bars.TryGetValue(box, out var bar))
            bar.Show();
    }

    private sealed class Bar
    {
        private readonly TextBox _box;
        private Border _card = null!;
        private Popup _popup = null!;
        private Button _cut = null!, _copy = null!, _paste = null!, _all = null!;
        private Decorator? _footer;
        private bool _reopen;
        private int _settleVersion;

        public Bar(TextBox box)
        {
            _box = box;

            // The theme's own menu is replaced: its popup opens beside the finger, not above the text.
            box.ContextFlyout = null;
            box.ContextRequested += (_, e) =>
            {
                e.Handled = true;
                Show();
            };
            box.LostFocus += (_, _) =>
            {
                _reopen = false;
                Hide();
            };

            // Holding on a word selects it, and the box only asks for a menu when the hold lands on a selection that
            // already exists; a fresh one gets the menu here.
            box.AddHandler(InputElement.HoldingEvent, (_, e) =>
            {
                if (e.HoldingState == HoldingState.Started && e.PointerType == PointerType.Touch)
                    Dispatcher.UIThread.Post(() => { if (HasSelection) Show(); }, DispatcherPriority.Background);
            }, RoutingStrategies.Bubble, handledEventsToo: true);

            box.PropertyChanged += (_, e) =>
            {
                if (e.Property == TextBox.TextProperty)
                {
                    _reopen = false;
                    Hide();
                }
                else if (e.Property == TextBox.SelectionStartProperty || e.Property == TextBox.SelectionEndProperty)
                {
                    // Dragging a handle: the menu goes while it moves and comes back once the selection has settled.
                    _reopen |= IsOpen;
                    Hide();
                    if (_reopen)
                        ShowWhenSettled();
                }
            };
        }

        private bool HasSelection => _box.SelectionStart != _box.SelectionEnd;

        private async void ShowWhenSettled()
        {
            var version = ++_settleVersion;
            await Task.Delay(350);
            if (version != _settleVersion)
                return;

            _reopen = false;
            if (_box.IsFocused && HasSelection)
                Show();
        }

        public bool IsOpen => _popup is { IsOpen: true };

        // Built on first use: most boxes are never long-pressed.
        private void Build()
        {
            var box = _box;
            var loc = LocalizationManager.Instance;
            _cut = Item(loc["TextMenu_Cut"], () => box.Cut());
            _copy = Item(loc["TextMenu_Copy"], () => { box.Copy(); box.ClearSelection(); });
            _paste = Item(loc["TextMenu_Paste"], () => box.Paste());
            _all = Item(loc["TextMenu_SelectAll"], () =>
            {
                _reopen = true;
                box.SelectAll();
            });

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.AddRange([_cut, _copy, _paste, _all]);
            var footer = _footer = new Decorator();
            UpdateFooter();

            _card = new Border
            {
                Background = Palette.Pick("#FFFFFF", "#272B33"),
                BorderBrush = Palette.Pick("#E3E5E8", "#363B44"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(3),
                // Room for the shadow, which the popup would otherwise clip.
                Margin = new Thickness(8),
                BoxShadow = new BoxShadows(new BoxShadow { OffsetY = 3, Blur = 14, Color = Color.FromArgb(0x38, 0, 0, 0) }),
                Child = new StackPanel { Children = { row, footer } }
            };

            _popup = new Popup
            {
                Child = _card,
                Placement = PlacementMode.Top,
                PlacementTarget = box,
                PlacementConstraintAdjustment = PopupPositionerConstraintAdjustment.SlideX | PopupPositionerConstraintAdjustment.FlipY,
                IsLightDismissEnabled = true,
                OverlayDismissEventPassThrough = true,
                WindowManagerAddShadowHint = false
            };
            _popup.Opened += (_, _) => _ = OverlayAnimator.FadeAsync(_card, 0, 1, FadeIn);
        }

        public void UpdateFooter()
        {
            if (_footer is null)
                return;

            _footer.Child = GetFooter(_box);
            _footer.IsVisible = _footer.Child is not null;
        }

        public void Hide()
        {
            if (!IsOpen)
                return;

            _popup.IsOpen = false;
            ((ISetLogicalParent)_popup).SetParent(null);
        }

        public void Show()
        {
            if (_popup is null)
                Build();

            _cut.IsVisible = _box.CanCut;
            _copy.IsVisible = _box.CanCopy;
            _paste.IsVisible = _box.CanPaste;
            _all.IsVisible = !string.IsNullOrEmpty(_box.Text) && _box.SelectedText?.Length != _box.Text.Length;
            if (!_cut.IsVisible && !_copy.IsVisible && !_paste.IsVisible && !_all.IsVisible)
                return;

            var (target, rect) = Anchor();
            _popup.PlacementTarget = target;
            _popup.PlacementRect = rect;
            if (!_popup.IsOpen)
            {
                _card.Opacity = 0;
                ((ISetLogicalParent)_popup).SetParent(_box);
                _popup.IsOpen = true;
            }
        }

        private static Rect Normalized(Point a, Point b) =>
            new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

        // The box in the target's coordinates.
        private Rect BoxIn(Control target) =>
            _box.TranslatePoint(default, target) is { } a &&
            _box.TranslatePoint(new Point(_box.Bounds.Width, _box.Bounds.Height), target) is { } b
                ? Normalized(a, b)
                : new Rect(_box.Bounds.Size);

        // The selection (or the caret) the bar is to sit above, with the control the rectangle is measured against.
        // It is given in the window's own coordinates, not the box's: a box laid out against the page's direction (an
        // English message in a Persian page) is mirrored, and a rectangle in its coordinates came out flipped, which put
        // the bar at the line's end instead of over the word. The rectangle is kept inside the box: a long message
        // scrolls, and a selection that has gone out of view would send the bar off screen.
        private (Control Target, Rect Rect) Anchor()
        {
            var target = TopLevel.GetTopLevel(_box) as Control ?? _box;
            var inside = BoxIn(target);
            var presenter = _box.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault();
            if (presenter?.TextLayout is not { } layout)
                return (target, inside);

            var start = Math.Min(_box.SelectionStart, _box.SelectionEnd);
            var length = Math.Abs(_box.SelectionEnd - _box.SelectionStart);
            Rect? union = null;
            foreach (var rect in length > 0 ? layout.HitTestTextRange(start, length) : [layout.HitTestTextPosition(_box.CaretIndex)])
                union = union is { } u ? u.Union(rect) : rect;

            if (union is not { } text || presenter.TranslatePoint(text.TopLeft, target) is not { } a ||
                presenter.TranslatePoint(text.BottomRight, target) is not { } b)
                return (target, inside);

            var word = Normalized(a, b);
            var left = Math.Clamp(word.Left, inside.Left, inside.Right);
            var right = Math.Clamp(word.Right, left, inside.Right);
            var top = Math.Clamp(word.Top, inside.Top, inside.Bottom);
            var bottom = Math.Clamp(word.Bottom, top, inside.Bottom);
            return (target, new Rect(left, top, right - left, bottom - top));
        }

        private Button Item(string text, Action action)
        {
            var button = new Button { Content = text, Focusable = false };
            button.Classes.Add("textmenu");
            button.Click += (_, _) =>
            {
                Hide();
                action();
            };
            return button;
        }
    }
}
