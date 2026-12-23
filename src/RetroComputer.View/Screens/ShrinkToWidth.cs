using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace RetroComputer.View.Screens;

/// <summary>
/// What must show its whole width: it is laid out in the width offered, or in <see cref="DesignWidth"/> where less is offered
/// and then scaled down, text and all, to fit. Never scaled up. Inside a <see cref="ZoomHost"/> it therefore grows with the
/// panel's Zoom only until it fills the panel's width.
/// </summary>
public sealed class ShrinkToWidth : Decorator
{
    public static readonly StyledProperty<double> DesignWidthProperty = AvaloniaProperty.Register<ShrinkToWidth, double>(nameof(DesignWidth));

    private double _scale = 1;

    static ShrinkToWidth() => AffectsMeasure<ShrinkToWidth>(DesignWidthProperty);

    /// <summary>The narrowest width the child is laid out in.</summary>
    public double DesignWidth
    {
        get => GetValue(DesignWidthProperty);
        set => SetValue(DesignWidthProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Child is not { } child)
            return default;

        var width = double.IsInfinity(availableSize.Width) ? DesignWidth : Math.Max(availableSize.Width, DesignWidth);
        child.Measure(new Size(width, double.PositiveInfinity));
        _scale = width > 0 ? Math.Min(1, availableSize.Width / width) : 1;
        // Set here, not in the arrange: a new measure can leave the arranged rectangle as it was, and no arrange follows.
        child.RenderTransformOrigin = RelativePoint.TopLeft;
        child.RenderTransform = new ScaleTransform(_scale, _scale);
        return new Size(child.DesiredSize.Width * _scale, child.DesiredSize.Height * _scale);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Child is { } child)
        {
            // A shrunk child keeps the width it was measured in; one at its own size takes what there is.
            var width = _scale < 1 ? DesignWidth : finalSize.Width;
            child.Arrange(new Rect(0, 0, width, child.DesiredSize.Height));
        }

        return finalSize;
    }
}
