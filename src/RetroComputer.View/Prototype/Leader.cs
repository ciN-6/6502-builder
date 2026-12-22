// PROTOTYPE (#323): the dotted leader of variant 3, big pixels in the discreet colour.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace RetroComputer.View.Prototype;

public sealed class Leader : Control
{
    public Leader()
    {
        MinWidth = 14;
        Height = 16;
        Margin = new Thickness(4, 0);
    }

    public override void Render(DrawingContext context)
    {
        var brush = (IBrush)Application.Current!.Resources["EdgeBrush"]!;
        // Dots on a grid counted from the right, so that they line up from one row to the next.
        for (var x = Bounds.Width - 2; x >= 0; x -= 6)
            context.FillRectangle(brush, new Rect(Math.Floor(x), 10, 2, 2));
    }
}
