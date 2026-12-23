using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Look;
using RetroComputer.View.Screens;

namespace RetroComputer.View.Look;

/// <summary>
/// An icon: a drawing on a grid of 8 by 8 cells, each a pixel of 2, so 16 pixels at Zoom 100%. It has one colour, the
/// text colour of what holds it, so it inverts with its button; it takes the sharp size of the pixel font for the Zoom of
/// its panel and the scale of its screen; and it redraws when the Palette changes.
/// </summary>
public sealed class Icon : Control
{
    /// <summary>The side of an icon at Zoom 100% on a screen at 100%, in pixels.</summary>
    public const double BaseSize = 16;

    public static readonly StyledProperty<IconKind> KindProperty = AvaloniaProperty.Register<Icon, IconKind>(nameof(Kind));
    public static readonly StyledProperty<bool> IsOnProperty = AvaloniaProperty.Register<Icon, bool>(nameof(IsOn));
    public static readonly StyledProperty<IBrush?> ForegroundProperty = TextElement.ForegroundProperty.AddOwner<Icon>();

    private ZoomHost? _host;

    static Icon()
    {
        AffectsRender<Icon>(KindProperty, IsOnProperty, ForegroundProperty);
    }

    public Icon()
    {
        // The panel's Zoom, not the screen, decides where a cell falls: rounding the size here would blur it.
        UseLayoutRounding = false;
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        Roles.RedrawOnChange(this);
    }

    /// <summary>What it draws.</summary>
    public IconKind Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    /// <summary>The second shape of a kind that has two: a Drawer open, a box checked, a Section open.</summary>
    public bool IsOn
    {
        get => GetValue(IsOnProperty);
        set => SetValue(IsOnProperty, value);
    }

    /// <summary>Its colour; unset, it is the text colour of what holds it.</summary>
    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>Its side now, in device-independent pixels.</summary>
    public double Side
    {
        get
        {
            var scale = _host is { Scale: > 0 } host ? host.Scale : 1;
            var screen = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
            // The panel's Zoom scales what it holds like a magnifier, so the size is divided by it to land on the sharp one.
            return SharpSize.Of(BaseSize, (int)Math.Round(scale * 100), screen) / scale;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _host = this.FindAncestorOfType<ZoomHost>();
        if (_host is not null)
            _host.PropertyChanged += OnHostChanged;
        InvalidateMeasure();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_host is not null)
            _host.PropertyChanged -= OnHostChanged;
        _host = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnHostChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ZoomHost.ScaleProperty)
        {
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    protected override Size MeasureOverride(Size availableSize) => new(Side, Side);

    public override void Render(DrawingContext context)
    {
        if (Foreground is not { } brush)
            return;

        var side = Side;
        var cell = side / IconShapes.Cells;
        var rows = IconShapes.Rows(Kind, IsOn);
        for (var y = 0; y < rows.Count; y++)
            for (var x = 0; x < IconShapes.Cells; x++)
                if (rows[y][x] == '#')
                    context.FillRectangle(brush, new Rect(x * cell, y * cell, cell, cell));
    }
}
