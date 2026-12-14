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
        // Rails, from Breadboard: tp at 0, tn one pitch below; bp and bn below the strips.
        const double left = 0;
        const double right = (Breadboard.Columns - 1) * Pitch;
        const double bottomRail = 16 * Pitch;
        RailLine(painter, left, right, -0.6 * Pitch, PlusRail);
        RailLine(painter, left, right, 1.6 * Pitch, MinusRail);
        RailLine(painter, left, right, bottomRail - 0.6 * Pitch, PlusRail);
        RailLine(painter, left, right, bottomRail + 1.6 * Pitch, MinusRail);

        // Row letters at both ends of the strips, column numbers above and below them.
        const string rows = "abcdefghij";
        for (var row = 0; row < rows.Length; row++)
        {
            var y = row < 5 ? (3 + row) * Pitch : (10 + row - 5) * Pitch;
            var name = PaintText.Raw(rows[row].ToString());
            painter.Text(name, new PaintPoint(-0.8 * Pitch, y), TextSize, Printing, TextAlignment.Centre);
            painter.Text(name, new PaintPoint(right + 0.8 * Pitch, y), TextSize, Printing, TextAlignment.Centre);
        }

        for (var column = 1; column <= Breadboard.Columns; column++)
        {
            if (column != 1 && column % 5 != 0)
                continue;

            var number = PaintText.Raw(column.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var x = (column - 1) * Pitch;
            painter.Text(number, new PaintPoint(x, 2.2 * Pitch), TextSize, Printing, TextAlignment.Centre);
            painter.Text(number, new PaintPoint(x, 14.8 * Pitch), TextSize, Printing, TextAlignment.Centre);
        }
    }

    private static void RailLine(IPainter painter, double left, double right, double y, PaintColor colour) =>
        painter.Line(new PaintPoint(left, y), new PaintPoint(right, y), new PaintStroke(colour, LineThickness));
}
