using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.View.Look;

/// <summary>
/// A knob drawn as a dial with a mark at the position it is turned to, between its two stops. Pressing it and dragging
/// turns it as on the workbench: up or to the right for clockwise, a degree for each pixel of the screen, a quarter with
/// Shift. Its data context is the <see cref="ControlViewModel"/> it turns.
/// </summary>
public sealed class KnobDial : Control
{
    public static readonly StyledProperty<int> ValueProperty = AvaloniaProperty.Register<KnobDial, int>(nameof(Value));
    public static readonly StyledProperty<int> LastProperty = AvaloniaProperty.Register<KnobDial, int>(nameof(Last), 1);
    public static readonly StyledProperty<IBrush?> ForegroundProperty = TextBlock.ForegroundProperty.AddOwner<KnobDial>();

    /// <summary>The side of a dial at Zoom 100%, in pixels.</summary>
    public const double Side = 32;

    /// <summary>How far the mark swings either side of straight up, in degrees.</summary>
    private const double Sweep = 135;

    private Point? _last;

    static KnobDial()
    {
        AffectsRender<KnobDial>(ValueProperty, LastProperty, ForegroundProperty);
        FocusableProperty.OverrideDefaultValue<KnobDial>(false);
    }

    public KnobDial()
    {
        Width = Side;
        Height = Side;
        Cursor = new Cursor(StandardCursorType.SizeAll);
        Roles.RedrawOnChange(this);
    }

    /// <summary>The position it is turned to.</summary>
    public int Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>The position at its far stop.</summary>
    public int Last
    {
        get => GetValue(LastProperty);
        set => SetValue(LastProperty, value);
    }

    /// <summary>Its colour; unset, the text colour.</summary>
    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var brush = Foreground ?? Roles.Of(PaletteRole.Text);
        var pen = new Pen(brush, 2);
        var centre = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var radius = Math.Min(Bounds.Width, Bounds.Height) / 2 - 1;
        context.DrawEllipse(null, pen, centre, radius, radius);
        var fraction = Last > 0 ? Math.Clamp(Value / (double)Last, 0, 1) : 0;
        var angle = (-Sweep + 2 * Sweep * fraction) * Math.PI / 180;
        var tip = new Point(centre.X + Math.Sin(angle) * (radius - 2), centre.Y - Math.Cos(angle) * (radius - 2));
        context.DrawLine(pen, centre, tip);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (DataContext is not ControlViewModel knob || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        e.Pointer.Capture(this);
        _last = e.GetPosition(TopLevel.GetTopLevel(this));
        knob.TakeKnob();
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_last is not { } last || DataContext is not ControlViewModel knob)
            return;
        var at = e.GetPosition(TopLevel.GetTopLevel(this));
        // Pixels of the screen, up and to the right positive, as the workbench counts them.
        knob.Turn(at.X - last.X + last.Y - at.Y, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        _last = at;
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _last = null;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _last = null;
    }
}
