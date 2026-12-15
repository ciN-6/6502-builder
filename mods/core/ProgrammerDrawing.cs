using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// What the programmer draws over its case: its name, the ZIF socket with its contacts and its lever; the chip in the socket is drawn by the game over it.
/// </summary>
public sealed class ProgrammerDrawing : IPartDrawing
{
    private const int Pitch = Package.PinPitchMils;
    private static readonly int Contacts = Programmer.Socket.PinCount;
    private static readonly int Rows = Programmer.Socket.Width.RowSpacingMils();
    private static readonly PaintPoint Pin1 = new(Programmer.Socket.XMils, Programmer.Socket.YMils);

    private static readonly PaintColor Silkscreen = new(0xF0, 0xF0, 0xE8);
    private static readonly PaintColor Socket = new(0x2A, 0x4E, 0x8C);
    private static readonly PaintColor SocketEdge = new(0x18, 0x30, 0x5C);
    private static readonly PaintColor Contact = new(0xD4, 0xB0, 0x48);
    private static readonly PaintColor Lever = new(0xB8, 0xBC, 0xC2);
    private static readonly PaintColor LeverEdge = new(0x70, 0x74, 0x7A);

    public void Draw(IPainter painter)
    {
        ArgumentNullException.ThrowIfNull(painter);
        painter.Text(PaintText.Raw("PROGRAMMER"), new PaintPoint(1300, 180), 110, Silkscreen, TextAlignment.Centre);
        painter.Text(PaintText.Raw("ZIF 28"), new PaintPoint(1300, 1400), 60, Silkscreen, TextAlignment.Centre);

        var length = (Contacts / 2 - 1) * Pitch;
        var socket = new PaintRectangle(Pin1.X - 2 * Pitch, Pin1.Y - Rows - 90, length + 2.6 * Pitch, Rows + 180);
        painter.Rectangle(socket, Socket, new PaintStroke(SocketEdge, 10), cornerRadius: 20);
        for (var i = 0; i < Contacts / 2; i++)
        {
            painter.Rectangle(new PaintRectangle(Pin1.X + i * Pitch - 25, Pin1.Y - 25, 50, 50), Contact);
            painter.Rectangle(new PaintRectangle(Pin1.X + i * Pitch - 25, Pin1.Y - Rows - 25, 50, 50), Contact);
        }

        // The lever, down: the socket is closed.
        var pivot = new PaintPoint(socket.X + 80, Pin1.Y + 40);
        painter.Rectangle(new PaintRectangle(pivot.X - 30, socket.Y + 40, 60, pivot.Y - socket.Y - 40), Lever, new PaintStroke(LeverEdge, 8), cornerRadius: 20);
        painter.Ellipse(pivot, 50, 50, Lever, new PaintStroke(LeverEdge, 8));
    }
}
