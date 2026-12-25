using System.Globalization;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// The names of a part's pins written on it, from its data alone: on a chip inside its body along each row, facing each
/// leg, as a pinout sticker; beside each lead of a part with two leads. A part has them once a pin's name says more than
/// its number, and only on a package the game draws with room for them (a DIP, a part with two leads): a module or an
/// instrument keeps its own board. They show once their text is about <see cref="MinimumPixels"/> tall on screen, and
/// always read level or upwards, never upside down, whichever way the part is turned. Pin names are never translated.
/// </summary>
public static class PinLabels
{
    /// <summary>How tall a label's text must be on screen, in pixels, to be drawn.</summary>
    public const double MinimumPixels = 8;

    /// <summary>The largest a label's text gets, in thousandths of an inch.</summary>
    public const double LargestMils = 40;

    /// <summary>How tall a tag's text is on screen, in pixels, whatever the zoom.</summary>
    public const double TagPixels = 13;

    /// <summary>The width of a character, as a share of the text's size: generous, so that a label never runs into the name.</summary>
    internal const double CharacterWidth = 0.62;

    /// <summary>The height of a capital letter, as a share of the text's size.</summary>
    private const double CapitalHeight = 0.72;

    /// <summary>How far inside a chip's body its labels start, in thousandths of an inch.</summary>
    private const double Inset = 8;

    /// <summary>How far beyond its lead's hole a label of a part with two leads starts, in thousandths of an inch.</summary>
    private const double LeadGap = 40;

    /// <summary>The ink of the labels.</summary>
    public static readonly PaintColor Ink = new(0xB4, 0xB4, 0xAC);

    /// <summary>The plate behind a label off a chip's body, and behind a tag.</summary>
    public static readonly PaintColor Plate = new(0x1A, 0x1A, 0x1C, 0xD8);

    /// <summary>The ink of a tag.</summary>
    public static readonly PaintColor TagInk = new(0xF4, 0xF4, 0xEE);

    /// <summary>Whether the part's pins are labelled: one of its pins' names says more than its number, on a DIP or a part with two leads.</summary>
    public static bool Has(PartData data) =>
        data.Package is DipPackage or TwoLeadPackage && data.Pins.Any(pin => pin.Name != Number(pin.Number));

    /// <summary>Whether this part of the build has its labels: a ghost part has none.</summary>
    public static bool Has(TopologyPart part) => part.Standing != PartStanding.Ghost && Has(part.Data);

    /// <summary>The tag naming a pin under the pointer: its number and its name, such as <c>40 · RESB</c>, or its number alone.</summary>
    public static string Tag(PartData data, int pin)
    {
        var name = data.Pins[pin - 1].Name;
        var number = Number(pin);
        return name == number ? number : $"{number} · {name}";
    }

    /// <summary>How tall the labels' text is, in thousandths of an inch: as large as the room between the name and the edge allows.</summary>
    public static double SizeMils(PartData data)
    {
        if (data.Package is not DipPackage)
            return LargestMils;

        var body = PackageGeometry.Body(data, PackageGeometry.PinOffsets(data));
        var name = Math.Min(80, body.Height * 0.42) * CapitalHeight;
        var room = (body.Height - name) / 2 - 2 * Inset;
        var longest = Math.Max(1, data.Pins.Max(pin => pin.Name.Length));
        return Math.Min(LargestMils, room / (CharacterWidth * longest));
    }

    /// <summary>
    /// Whether a text <paramref name="sizeMils"/> tall, in thousandths of an inch, is about <see cref="MinimumPixels"/> tall on
    /// screen at this zoom: the one threshold of the pins' names and of the <b>Name</b> a player gave a part.
    /// </summary>
    public static bool IsLegible(double sizeMils, double zoom) =>
        sizeMils * WorkbenchViewModel.PixelsPerMil * zoom >= MinimumPixels * (1 - 1e-9);

    /// <summary>The zoom from which the part's labels are drawn.</summary>
    public static double LegibleZoom(PartData data) => MinimumPixels / (SizeMils(data) * WorkbenchViewModel.PixelsPerMil);

    /// <summary>Whether the part's labels are drawn at this zoom.</summary>
    public static bool AreLegible(PartData data, double zoom) => zoom >= LegibleZoom(data) * (1 - 1e-9);

    /// <summary>
    /// Draws the part's labels on a painter in the workbench's coordinates, if it has them and they are legible at
    /// <paramref name="zoom"/>.
    /// </summary>
    /// <param name="workbench">The painter, in the workbench's coordinates; one that turns texts writes a chip's upwards.</param>
    /// <param name="data">The part's data.</param>
    /// <param name="origin">Its origin on the workbench.</param>
    /// <param name="pins">Where its pins are on the workbench.</param>
    /// <param name="orientation">Which way it is turned around its origin.</param>
    /// <param name="zoom">How close the player looks.</param>
    public static void Draw(IPainter workbench, PartData data, PaintPoint origin, IReadOnlyList<PaintPoint> pins, Orientation orientation, double zoom)
    {
        if (!Has(data) || !AreLegible(data, zoom))
            return;

        switch (data.Package)
        {
            case DipPackage dip: Dip(workbench, data, dip, origin, orientation); break;
            case TwoLeadPackage when pins.Count == 2: Leads(workbench, data, pins); break;
        }
    }

    /// <summary>
    /// Draws a tag at the same size on screen whatever the zoom, beside the point it names: a pin under the pointer, or
    /// the pin a reference hovered points at.
    /// </summary>
    public static void DrawTag(IPainter workbench, PinTag tag, double zoom)
    {
        var mils = 1 / (WorkbenchViewModel.PixelsPerMil * zoom);
        var size = TagPixels * mils;
        var at = tag.At + new PaintPoint(14 * mils, -16 * mils);
        var width = tag.Text.Length * CharacterWidth * size;
        workbench.Rectangle(new PaintRectangle(at.X - 4 * mils, at.Y - size * 0.75, width + 8 * mils, size * 1.5), Plate, cornerRadius: 4 * mils);
        workbench.Text(PaintText.Raw(tag.Text), at, size, TagInk);
    }

    private static void Dip(IPainter workbench, PartData data, DipPackage dip, PaintPoint origin, Orientation orientation)
    {
        var offsets = PackageGeometry.PinOffsets(data);
        var body = PackageGeometry.Body(data, offsets);
        var rows = dip.Width.RowSpacingMils();
        var size = SizeMils(data);
        for (var pin = 1; pin <= offsets.Length; pin++)
        {
            if (!dip.HasLeg(pin))
                continue;
            // From the edge by its leg, inwards: up from the bottom row, down from the top one, before the part is turned.
            var offset = offsets[pin - 1];
            var bottom = offset.Y > -rows / 2.0;
            var anchor = new PaintPoint(offset.X, bottom ? body.Bottom - Inset : body.Y + Inset);
            var inwards = orientation.Rotate(new PaintPoint(0, bottom ? -1 : 1));
            Inwards(workbench, data.Pins[pin - 1].Name, orientation.Rotate(anchor) + origin, inwards, size);
        }
    }

    /// <summary>A label starting at <paramref name="at"/> and running <paramref name="inwards"/>: level across, upwards along.</summary>
    private static void Inwards(IPainter workbench, string name, PaintPoint at, PaintPoint inwards, double size)
    {
        var text = PaintText.Raw(name);
        if (Math.Abs(inwards.X) > Math.Abs(inwards.Y))
            workbench.Text(text, at, size, Ink, inwards.X > 0 ? TextAlignment.Left : TextAlignment.Right);
        else if (workbench is IOrientedTextPainter oriented)
            oriented.Text(text, at, size, Ink, inwards.Y < 0 ? TextAlignment.Left : TextAlignment.Right, Orientation.ThreeQuarters);
        else
            workbench.Text(text, at, size, Ink, TextAlignment.Centre);
    }

    /// <summary>Each lead's name just beyond its hole, away from the other lead, level, on a plate.</summary>
    private static void Leads(IPainter workbench, PartData data, IReadOnlyList<PaintPoint> pins)
    {
        var (dx, dy) = (pins[1].X - pins[0].X, pins[1].Y - pins[0].Y);
        var length = Math.Sqrt(dx * dx + dy * dy);
        var along = length == 0 ? new PaintPoint(1, 0) : new PaintPoint(dx / length, dy / length);
        const double size = LargestMils;
        for (var pin = 1; pin <= 2; pin++)
        {
            var away = pin == 1 ? new PaintPoint(-along.X, -along.Y) : along;
            var name = data.Pins[pin - 1].Name;
            var width = name.Length * CharacterWidth * size;
            var level = Math.Abs(away.X) >= Math.Abs(away.Y);
            var at = pins[pin - 1] + new PaintPoint(away.X * (level ? LeadGap : 0), away.Y * (LeadGap + (level ? 0 : size / 2)));
            var alignment = !level ? TextAlignment.Centre : away.X > 0 ? TextAlignment.Left : TextAlignment.Right;
            var left = alignment switch
            {
                TextAlignment.Left => at.X,
                TextAlignment.Right => at.X - width,
                _ => at.X - width / 2,
            };
            workbench.Rectangle(new PaintRectangle(left - 6, at.Y - size * 0.7, width + 12, size * 1.4), Plate, cornerRadius: 6);
            workbench.Text(PaintText.Raw(name), at, size, Ink, alignment);
        }
    }

    private static string Number(int pin) => pin.ToString(CultureInfo.InvariantCulture);
}

/// <summary>A pin named on the workbench, at any zoom.</summary>
/// <param name="At">Where the pin is on the workbench.</param>
/// <param name="Text">What names it: its number and its name under the pointer, its name for a reference hovered.</param>
public sealed record PinTag(PaintPoint At, string Text);
