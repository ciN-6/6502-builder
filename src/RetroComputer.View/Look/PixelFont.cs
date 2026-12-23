using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Look;
using RetroComputer.View.Screens;

namespace RetroComputer.View.Look;

/// <summary>
/// Pixel lettering for a control: <see cref="BaseSizeProperty"/> gives its size at Zoom 100% on a screen at 100%, and the
/// control takes the pixel font, drawn with no smoothing, at the size <see cref="SharpSize"/> picks for the Zoom of the
/// panel it sits in and the scale of its screen. A style cannot set <c>TextOptions.TextRenderingMode</c>, so this attached
/// property does it.
/// </summary>
public static class PixelFont
{
    public static readonly AttachedProperty<double> BaseSizeProperty =
        AvaloniaProperty.RegisterAttached<Control, double>("BaseSize", typeof(PixelFont), double.NaN);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, Follower> Followers = [];

    static PixelFont()
    {
        BaseSizeProperty.Changed.AddClassHandler<Control>((control, args) =>
        {
            if (args.NewValue is double size && !double.IsNaN(size))
            {
                control.SetValue(TextElement.FontFamilyProperty, Fonts.Pixel);
                TextOptions.SetTextRenderingMode(control, TextRenderingMode.Alias);
                Followers.GetValue(control, key => new Follower(key)).Update();
            }
        });
    }

    public static double GetBaseSize(Control control) => control.GetValue(BaseSizeProperty);

    public static void SetBaseSize(Control control, double value) => control.SetValue(BaseSizeProperty, value);

    /// <summary>Keeps one control's size right: when it joins a window, and when its panel's Zoom changes.</summary>
    private sealed class Follower
    {
        private readonly Control _control;
        private ZoomHost? _host;

        public Follower(Control control)
        {
            _control = control;
            control.AttachedToVisualTree += (_, _) =>
            {
                Unfollow();
                _host = control.FindAncestorOfType<ZoomHost>();
                if (_host is not null)
                    _host.PropertyChanged += OnHostChanged;
                Update();
            };
            control.DetachedFromVisualTree += (_, _) => Unfollow();
        }

        public void Update()
        {
            var baseSize = GetBaseSize(_control);
            if (double.IsNaN(baseSize))
                return;
            var scale = _host is { Scale: > 0 } host ? host.Scale : 1;
            var screen = TopLevel.GetTopLevel(_control)?.RenderScaling ?? 1;
            // The panel's Zoom scales what it holds like a magnifier, so the size is divided by it to land on the sharp one.
            var size = SharpSize.Of(baseSize, (int)Math.Round(scale * 100), screen) / scale;
            _control.SetValue(TextElement.FontSizeProperty, size);
        }

        private void OnHostChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == ZoomHost.ScaleProperty)
                Update();
        }

        private void Unfollow()
        {
            if (_host is not null)
                _host.PropertyChanged -= OnHostChanged;
            _host = null;
        }
    }
}
