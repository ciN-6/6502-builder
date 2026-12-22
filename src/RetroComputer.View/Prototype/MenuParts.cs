// PROTOTYPE, to throw away (#322): the drawn parts of the main menu.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace RetroComputer.View.Prototype;

public abstract class LiveControl : Control
{
    protected LiveControl()
    {
        AttachedToVisualTree += (_, _) => Look.Changed += InvalidateVisual;
        DetachedFromVisualTree += (_, _) => Look.Changed -= InvalidateVisual;
    }

    protected static IBrush Brush(string key) => (IBrush)Application.Current!.Resources[key]!;
}

/// <summary>Light scan lines: one dark line of 2 px, the grain of the frames, out of two.</summary>
public sealed class ScanLines : LiveControl
{
    private static readonly IBrush Dark = new SolidColorBrush(Color.FromArgb(0x38, 0, 0, 0)).ToImmutable();
    public ScanLines() => IsHitTestVisible = false;
    public override void Render(DrawingContext context)
    {
        if (!Look.Scan) return;
        for (var y = 0; y < Bounds.Height; y += 4) context.FillRectangle(Dark, new Rect(0, y, Bounds.Width, 2));
    }
}

/// <summary>Four colours of a palette side by side: the current one's, or a fixed one's.</summary>
public sealed class Swatch : LiveControl
{
    public int Palette { get; set; } = -1;
    public int Cell { get; set; } = 8;
    protected override Size MeasureOverride(Size availableSize) => new(Cell * 4, Cell * 2);
    public override void Render(DrawingContext context)
    {
        var colours = Look.ColoursOf(Palette < 0 ? Look.Palette : Palette);
        int[] shown = [1, 3, 4, 5];
        for (var i = 0; i < 4; i++) context.FillRectangle(new SolidColorBrush(Color.Parse(colours[shown[i]])), new Rect(i * Cell, 0, Cell, Cell * 2));
    }
}

public sealed class PaletteName : TextBlock
{
    protected override Type StyleKeyOverride => typeof(TextBlock);
    public string Before { get; set; } = "";
    public PaletteName()
    {
        void Show() => Text = Before + Look.PaletteName;
        AttachedToVisualTree += (_, _) => { Look.Changed += Show; Show(); };
        DetachedFromVisualTree += (_, _) => Look.Changed -= Show;
    }
}

/// <summary>A chip seen from above, in pixels of 4: its body, its notch, the dot of pin 1 and 20 pins a side.</summary>
public sealed class Chip : LiveControl
{
    public override void Render(DrawingContext context)
    {
        const int g = 4;
        var (w, h) = ((int)Bounds.Width / g * g, (int)Bounds.Height / g * g);
        const int pin = 5 * g;
        void Fill(string key, double x, double y, double width, double height) => context.FillRectangle(Brush(key), new Rect(x, y, width, height));
        var step = (w - 8 * g) / 20 / g * g;
        var start = (w - 19 * step - 4 * g) / 2 / g * g;
        for (var i = 0; i < 20; i++)
        {
            Fill("LineBrush", start + i * step, 0, 4 * g, pin);
            Fill("LineBrush", start + i * step, h - pin, 4 * g, pin);
        }
        Fill("LineBrush", 0, pin, w, h - 2 * pin);
        Fill("StripBrush", g, pin + g, w - 2 * g, h - 2 * pin - 2 * g);
        var middle = h / 2 / g * g;
        Fill("LineBrush", 0, middle - 5 * g, 5 * g, 10 * g);
        Fill("PanelBrush", 0, middle - 4 * g, 4 * g, 8 * g);
        Fill("LineBrush", 6 * g, h - pin - 6 * g, 3 * g, 3 * g);
    }
}
