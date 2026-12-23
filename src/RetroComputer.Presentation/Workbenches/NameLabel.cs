using RetroComputer.Modding;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// The <b>Name</b> a player gave a part whose package carries no name of its own (an LED, a resistor, a push-button, a
/// breadboard): a small label just under the part, level whichever way the part is turned. It shows at the zoom the largest pin
/// names do (<see cref="PinLabels.MinimumPixels"/>); a part with no Name has none.
/// </summary>
public static class NameLabel
{
    /// <summary>How tall the label's text is, in thousandths of an inch.</summary>
    public const double SizeMils = PinLabels.LargestMils;

    /// <summary>How far under the part the label starts, in thousandths of an inch.</summary>
    private const double Gap = 14;

    /// <summary>The zoom from which a label is drawn.</summary>
    public static double LegibleZoom => PinLabels.MinimumPixels / (SizeMils * WorkbenchViewModel.PixelsPerMil);

    /// <summary>Draws the label under a part's bounds, on a painter in the workbench's coordinates, if it is legible at <paramref name="zoom"/>.</summary>
    public static void Draw(IPainter workbench, string name, PaintRectangle bounds, double zoom)
    {
        if (!PinLabels.IsLegible(SizeMils, zoom))
            return;
        var width = name.Length * PinLabels.CharacterWidth * SizeMils;
        var at = new PaintPoint(bounds.Centre.X, bounds.Bottom + Gap + SizeMils * 0.7);
        workbench.Rectangle(new PaintRectangle(at.X - width / 2 - 6, at.Y - SizeMils * 0.7, width + 12, SizeMils * 1.4), PinLabels.Plate, cornerRadius: 6);
        workbench.Text(PaintText.Raw(name), at, SizeMils, PinLabels.TagInk, TextAlignment.Centre);
    }
}
