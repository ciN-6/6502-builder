using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// What the <see cref="ArduinoMega"/> draws over its board: the USB socket and the power jack on its left edge, the
/// ATmega2560 in the middle, its name, and beside each header the names of its pins, never translated.
/// </summary>
public sealed class ArduinoMegaDrawing : IPartDrawing
{
    private static readonly PaintColor Silkscreen = new(0xF0, 0xF0, 0xE8);
    private static readonly PaintColor Metal = new(0xB8, 0xBC, 0xC2);
    private static readonly PaintColor MetalEdge = new(0x70, 0x74, 0x7A);
    private static readonly PaintColor Jack = new(0x1A, 0x1A, 0x1C);
    private static readonly PaintColor Chip = new(0x22, 0x22, 0x26);
    private static readonly PaintColor ChipEdge = new(0x0E, 0x0E, 0x10);

    public void Draw(IPainter painter)
    {
        painter.Rectangle(new PaintRectangle(-120, 250, 600, 450), Metal, new PaintStroke(MetalEdge, 10), cornerRadius: 10);
        painter.Rectangle(new PaintRectangle(-60, 1500, 520, 360), Jack, new PaintStroke(MetalEdge, 10), cornerRadius: 30);

        var chip = new PaintRectangle(1900, 700, 700, 700);
        painter.Rectangle(chip, Chip, new PaintStroke(ChipEdge, 10), cornerRadius: 10);
        painter.Text(PaintText.Raw("ATMEGA2560"), new PaintPoint(chip.Centre.X, chip.Centre.Y), 60, Silkscreen, TextAlignment.Centre);

        painter.Text(PaintText.Raw("ARDUINO"), new PaintPoint(1000, 1000), 130, Silkscreen, TextAlignment.Centre);
        painter.Text(PaintText.Raw("MEGA 2560"), new PaintPoint(1000, 1180), 100, Silkscreen, TextAlignment.Centre);

        var board = ArduinoMega.Board;
        foreach (var header in board.Headers)
        {
            for (var i = 0; i < header.Pins.Count; i++)
            {
                var pin = header.Pins[i];
                var at = header.PinAt(i);
                var name = ArduinoMega.PinNames[pin - 1];
                if (header.Direction == HeaderDirection.Down)
                {
                    // The double header: even pins named on its left, odd pins on its right.
                    var left = header.XMils < board.WidthMils - 250;
                    painter.Text(PaintText.Raw(name), new PaintPoint(at.X + (left ? -70 : 70), at.Y), 40, Silkscreen,
                        left ? TextAlignment.Right : TextAlignment.Left);
                }
                else
                {
                    var below = at.Y < board.HeightMils / 2.0;
                    painter.Text(PaintText.Raw(name), new PaintPoint(at.X, at.Y + (below ? 90 : -90)), 32, Silkscreen, TextAlignment.Centre);
                }
            }
        }
    }
}
