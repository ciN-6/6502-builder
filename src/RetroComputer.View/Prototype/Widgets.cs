// PROTOTYPE (#323): the Control panel's switch and knob, big pixels of 2, one colour, no rounding.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace RetroComputer.View.Prototype;

public abstract class BigPixels : Control
{
    protected const int Grain = 2;

    protected BigPixels()
    {
        AttachedToVisualTree += (_, _) => Look.Changed += Refresh;
        DetachedFromVisualTree += (_, _) => Look.Changed -= Refresh;
        Cursor = new Cursor(StandardCursorType.Hand);
    }

    private void Refresh()
    {
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected static IBrush Brush(string role) => (IBrush)Application.Current!.Resources[role]!;

    protected static void Fill(DrawingContext context, IBrush brush, int x, int y, int width = 1, int height = 1) =>
        context.FillRectangle(brush, new Rect(x * Grain, y * Grain, width * Grain, height * Grain));
}

/// <summary>An on/off switch: a frame with a solid block at the side it is on.</summary>
public sealed class BigSwitch : BigPixels
{
    private bool _on = true;

    public event Action<bool>? Toggled;

    public bool On => _on;

    protected override Size MeasureOverride(Size availableSize) => new(24 * Grain, 12 * Grain);

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        var brush = Brush(_on ? "AccentBrush" : "LineBrush");
        Fill(context, brush, 0, 0, 24);
        Fill(context, brush, 0, 11, 24);
        Fill(context, brush, 0, 0, 1, 12);
        Fill(context, brush, 23, 0, 1, 12);
        Fill(context, brush, _on ? 13 : 2, 2, 9, 8);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        _on = !_on;
        InvalidateVisual();
        Toggled?.Invoke(_on);
        e.Handled = true;
    }
}

/// <summary>A knob turned by the wheel or by dragging up and down: a pixel dial, or a bar of 20 blocks in variant 3.</summary>
public sealed class Knob : BigPixels
{
    private double _value = 42;
    private double _dragFrom, _valueAtDrag;

    public event Action<int>? Turned;

    private void Set(double value)
    {
        _value = Math.Clamp(value, 0, 100);
        InvalidateVisual();
        Turned?.Invoke((int)Math.Round(_value));
    }

    protected override Size MeasureOverride(Size availableSize) =>
        Look.Form == 2 ? new(59 * Grain, 10 * Grain) : new(36 * Grain, 36 * Grain);

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        var brush = Brush("LineBrush");
        if (Look.Form == 2)
        {
            var lit = (int)Math.Round(_value / 5, MidpointRounding.AwayFromZero);
            for (var i = 0; i < 20; i++)
                if (i < lit) Fill(context, Brush("AccentBrush"), i * 3, 0, 2, 10);
                else Fill(context, Brush("EdgeBrush"), i * 3, 0, 2, 10);
            return;
        }

        const int side = 36;
        const double centre = 17.5;
        var radius = Look.Form == 1 ? 12.0 : 15.0;
        // From seven o'clock to five o'clock, clockwise.
        var angle = (135 + _value * 2.7) * Math.PI / 180;
        for (var y = 0; y < side; y++)
            for (var x = 0; x < side; x++)
            {
                double dx = x - centre, dy = y - centre, r = Math.Sqrt(dx * dx + dy * dy);
                if (Math.Abs(r - radius) <= 0.75) Fill(context, brush, x, y);
            }
        for (var step = 3.0; step <= radius - 2; step += 0.5)
            Fill(context, Brush("AccentBrush"), (int)Math.Round(centre + Math.Cos(angle) * step - 0.5), (int)Math.Round(centre + Math.Sin(angle) * step - 0.5), 2, 2);
        if (Look.Form != 1) return;
        for (var tick = 0; tick <= 10; tick++)
        {
            var at = (135 + tick * 27) * Math.PI / 180;
            for (var step = radius + 2.5; step <= radius + 5; step += 0.5)
                Fill(context, brush, (int)Math.Round(centre + Math.Cos(at) * step), (int)Math.Round(centre + Math.Sin(at) * step));
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        Set(_value + Math.Sign(e.Delta.Y) * 2);
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        e.Pointer.Capture(this);
        _dragFrom = e.GetPosition(this).Y;
        _valueAtDrag = _value;
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (e.Pointer.Captured == this) Set(_valueAtDrag + (_dragFrom - e.GetPosition(this).Y));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) => e.Pointer.Capture(null);
}
