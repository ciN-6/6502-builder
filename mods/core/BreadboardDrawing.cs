using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// What the <see cref="Breadboard"/> draws over its package: a red line along each + rail and a blue one
/// along each − rail, and the names of its rows and columns as printed on the board, never translated.
/// </summary>
public sealed class BreadboardDrawing : IPartDrawing
{
    public static readonly PaintColor PlusRail = new(0xD0, 0x40, 0x40);
    public static readonly PaintColor MinusRail = new(0x40, 0x70, 0xD0);
    private static readonly PaintColor Printing = new(0x8A, 0x86, 0x7C);

    private const int Pitch = Package.PinPitchMils;
    private const double LineThickness = 12;
    private const double TextSize = 42;

    public void Draw(IPainter painter)
    {
        var powered = painter.Grade?.Id == Breadboard.PoweredGradeId;

        // Rails, from Breadboard: tp at 0, tn one pitch below; bp and bn below the strips.
        const double left = 0;
        const double right = (Breadboard.Columns - 1) * Pitch;
        double bottomRail = Breadboard.BottomRailY(powered);
        RailLine(painter, left, right, -0.6 * Pitch, PlusRail);
        RailLine(painter, left, right, 1.6 * Pitch, MinusRail);
        RailLine(painter, left, right, bottomRail - 0.6 * Pitch, PlusRail);
        RailLine(painter, left, right, bottomRail + 1.6 * Pitch, MinusRail);

        // The powered board says what its rails are held at, at both ends of each, on the board between its edge and the first hole.
        if (powered)
        {
            RailName(painter, left, right, 0, "+5V", PlusRail);
            RailName(painter, left, right, Pitch, "GND", MinusRail);
            RailName(painter, left, right, bottomRail, "+5V", PlusRail);
            RailName(painter, left, right, bottomRail + Pitch, "GND", MinusRail);
        }

        // Row letters at both ends of the strips, column numbers above and below them.
        var perStrip = powered ? 6 : 5;
        var rows = powered ? "abcdefghijkl" : "abcdefghij";
        var bottomFirstRow = (Breadboard.TopRowY + (perStrip - 1) * Pitch + Breadboard.GrooveMils) / Pitch;
        for (var row = 0; row < rows.Length; row++)
        {
            var y = row < perStrip ? (3 + row) * Pitch : (bottomFirstRow + row - perStrip) * Pitch;
            var name = PaintText.Raw(rows[row].ToString());
            painter.Text(name, new PaintPoint(-0.8 * Pitch, y), TextSize, Printing, TextAlignment.Centre);
            painter.Text(name, new PaintPoint(right + 0.8 * Pitch, y), TextSize, Printing, TextAlignment.Centre);
        }

        var lastRow = powered ? 18 : 16;
        for (var column = 1; column <= Breadboard.Columns; column++)
        {
            if (column != 1 && column % 5 != 0)
                continue;

            var number = PaintText.Raw(column.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var x = (column - 1) * Pitch;
            painter.Text(number, new PaintPoint(x, 2.2 * Pitch), TextSize, Printing, TextAlignment.Centre);
            painter.Text(number, new PaintPoint(x, (lastRow - 1.2) * Pitch), TextSize, Printing, TextAlignment.Centre);
        }
    }

    private static void RailName(IPainter painter, double left, double right, double y, string name, PaintColor colour)
    {
        var text = PaintText.Raw(name);
        painter.Text(text, new PaintPoint(left + Pitch, y), TextSize, colour, TextAlignment.Centre);
        painter.Text(text, new PaintPoint(right - Pitch, y), TextSize, colour, TextAlignment.Centre);
    }

    private static void RailLine(IPainter painter, double left, double right, double y, PaintColor colour) =>
        painter.Line(new PaintPoint(left, y), new PaintPoint(right, y), new PaintStroke(colour, LineThickness));
}
