using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using RetroComputer.Presentation.Instruments;
using RetroComputer.Presentation.Panels;
using RetroComputer.View.Look;

namespace RetroComputer.View.Screens;

/// <summary>
/// The oscilloscope's screen: the grid, the two traces, the trigger's marks and the cursors, in the Palette's colours. The
/// pointer and the wheel on it go to the view model, in pixels of the plot.
/// </summary>
public sealed class OscilloscopeScreen : Control
{
    /// <summary>The room beside the plot for the 0 V marks on the left and the trigger's level on the right.</summary>
    private const double LeftMargin = 14, RightMargin = 20;

    private OscilloscopeViewModel? _scope;

    public OscilloscopeScreen()
    {
        ClipToBounds = true;
        Cursor = new Cursor(StandardCursorType.Cross);
        Roles.RedrawOnChange(this);
    }

    /// <summary>Where the capture is drawn, inside the screen.</summary>
    public Rect Plot => new(LeftMargin, 0, Math.Max(0, Bounds.Width - LeftMargin - RightMargin), Bounds.Height);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Follow(DataContext as OscilloscopeViewModel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Follow(null);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Follow(DataContext as OscilloscopeViewModel);
    }

    private void Follow(OscilloscopeViewModel? scope)
    {
        if (_scope is not null)
            _scope.Changed -= OnChanged;
        _scope = scope;
        if (_scope is not null)
            _scope.Changed += OnChanged;
        InvalidateVisual();
    }

    private void OnChanged(object? sender, EventArgs e) => InvalidateVisual();

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_scope is null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        var at = e.GetPosition(this) - Plot.TopLeft;
        _scope.Press(at.X, at.Y, Plot.Width, Plot.Height);
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_scope is null || !ReferenceEquals(e.Pointer.Captured, this))
            return;
        var at = e.GetPosition(this) - Plot.TopLeft;
        _scope.Drag(at.X, at.Y, Plot.Width, Plot.Height);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        e.Pointer.Capture(null);
        _scope?.Release();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        // With Ctrl it is the panel's Zoom.
        if (_scope is null || e.KeyModifiers.HasFlag(KeyModifiers.Control))
            return;
        _scope.Wheel(e.Delta.Y);
        e.Handled = true;
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Roles.Of(PaletteRole.InputBackground), new Rect(Bounds.Size));
        var grid = new Pen(Roles.Of(PaletteRole.SubtleBorder), 1);
        var axis = new Pen(Roles.Of(PaletteRole.FrameStroke), 1);
        var plot = Plot;
        for (var x = 0; x <= OscilloscopeScales.DivisionsAcross; x++)
        {
            var at = plot.X + x * plot.Width / OscilloscopeScales.DivisionsAcross;
            context.DrawLine(x == OscilloscopeScales.DivisionsAcross / 2 ? axis : grid, new Point(at, plot.Top), new Point(at, plot.Bottom));
        }

        var division = plot.Height / OscilloscopeScales.DivisionsUp;
        for (var y = 0; y <= OscilloscopeScales.DivisionsUp; y++)
        {
            var at = plot.Y + y * division;
            context.DrawLine(y == OscilloscopeScales.DivisionsUp / 2 ? axis : grid, new Point(plot.Left, at), new Point(plot.Right, at));
        }

        if (_scope is not { PlacedId: not null } scope || plot.Width <= 0)
            return;

        for (var channel = 1; channel >= 0; channel--)
        {
            if (!scope.IsShown(channel))
                continue;
            var brush = Roles.Of(channel == 0 ? PaletteRole.ScopeChannel1 : PaletteRole.ScopeChannel2);
            var zero = plot.Bottom - scope.ZeroDivisions(channel) * division;
            var volts = scope.VoltsPerDivision(channel);
            double Height(double value) => Math.Clamp(zero - value / volts * division, plot.Top + 1, plot.Bottom - 1);

            // Where its 0 V is: a pointer beside the plot.
            var ground = Math.Clamp(zero, plot.Top, plot.Bottom);
            Triangle(context, brush, new Point(1, ground - 5), new Point(plot.Left - 1, ground), new Point(1, ground + 5));
            if (scope.HasCapture)
                Trace(context, new Pen(brush, 1.5), plot, scope.Lows(channel), scope.Highs(channel), Height);
        }

        TriggerMarks(context, scope, plot);
        CursorLines(context, scope, plot);

        var state = Formatted(scope.StateText.Text, Roles.Of(PaletteRole.Highlight));
        context.DrawText(state, new Point(plot.Right - state.Width - 4, 4));
        var time = Formatted(scope.TimeBaseText?.Text ?? "", Roles.Of(PaletteRole.Text));
        context.DrawText(time, new Point(plot.Left + 4, 4));
    }

    /// <summary>A line through every column, from its lowest to its highest, from the end nearest where the last one left off.</summary>
    private static void Trace(DrawingContext context, IPen pen, Rect plot, ReadOnlySpan<double> low, ReadOnlySpan<double> high, Func<double, double> height)
    {
        var wide = plot.Width / OscilloscopeScales.Columns;
        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            var last = 0.0;
            for (var k = 0; k < OscilloscopeScales.Columns; k++)
            {
                var x = plot.X + (k + 0.5) * wide;
                var (first, second) = (height(low[k]), height(high[k]));
                // The first column has none before it: it ends at the end nearest the second.
                var next = k == 0 ? (height(low[1]) + height(high[1])) / 2 : 0;
                if (k == 0 ? Math.Abs(first - next) < Math.Abs(second - next) : Math.Abs(second - last) < Math.Abs(first - last))
                    (first, second) = (second, first);
                if (k == 0)
                    path.BeginFigure(new Point(x, first), false);
                else
                    path.LineTo(new Point(x, first));
                path.LineTo(new Point(x, second));
                last = second;
            }

            path.EndFigure(false);
        }

        context.DrawGeometry(null, pen, geometry);
    }

    private static void TriggerMarks(DrawingContext context, OscilloscopeViewModel scope, Rect plot)
    {
        var brush = Roles.Of(PaletteRole.Highlight);
        var level = plot.Y + scope.LevelY(plot.Height);
        context.DrawLine(new Pen(brush, 1, new DashStyle([5, 5], 0)), new Point(plot.Left, level), new Point(plot.Right, level));
        context.FillRectangle(brush, new Rect(plot.Right + 2, level - 8, RightMargin - 3, 16));
        var t = Formatted("T", Roles.Of(PaletteRole.InputBackground));
        context.DrawText(t, new Point(plot.Right + 2 + (RightMargin - 3 - t.Width) / 2, level - t.Height / 2));

        var place = plot.X + plot.Width * scope.TriggerPosition / 100;
        Triangle(context, brush, new Point(place - 7, 0), new Point(place + 7, 0), new Point(place, 11));
    }

    private static void CursorLines(DrawingContext context, OscilloscopeViewModel scope, Rect plot)
    {
        if (scope.Cursors == CursorKind.Off)
            return;
        var brush = Roles.Of(PaletteRole.ScopeCursor);
        var pen = new Pen(brush, 1);
        for (var i = 0; i < 2; i++)
        {
            var name = Formatted(i == 0 ? "A" : "B", brush);
            if (scope.Cursors == CursorKind.Time)
            {
                var x = plot.X + scope.CursorPlaces[i] * plot.Width;
                context.DrawLine(pen, new Point(x, plot.Top), new Point(x, plot.Bottom));
                context.DrawText(name, new Point(x + 3, plot.Bottom - name.Height - 2));
            }
            else
            {
                var y = plot.Bottom - scope.CursorPlaces[i] * plot.Height;
                context.DrawLine(pen, new Point(plot.Left, y), new Point(plot.Right, y));
                context.DrawText(name, new Point(plot.Left + 4, y - name.Height));
            }
        }
    }

    private static void Triangle(DrawingContext context, IBrush brush, Point a, Point b, Point c)
    {
        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            path.BeginFigure(a, true);
            path.LineTo(b);
            path.LineTo(c);
            path.EndFigure(true);
        }

        context.DrawGeometry(brush, null, geometry);
    }

    private static FormattedText Formatted(string text, IBrush brush) => new(
        text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, 12, brush);
}
