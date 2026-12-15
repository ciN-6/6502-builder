using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The AT28C256, <c>core.at28c256</c>: a 32 KiB EEPROM in a wide 28-pin DIP. Its bytes are non-volatile
/// (<see cref="PartData.Content"/>): they are part of the build, go with the chip and survive power-off, and a new one
/// from the inventory is erased, every byte <c>$FF</c>. It is read only: with CE and OE low and WE high it drives the byte
/// at the address on A0–A14 onto I/O0–I/O7, at once; otherwise its outputs are released. Writing it in the circuit (WE
/// low) is not simulated in the first milestone: WE is tied high and a programmer writes it.
/// </summary>
/// <remarks>An address pin at no level, such as <see cref="NetValue.X"/>, puts <see cref="NetValue.X"/> on every output.</remarks>
public sealed class At28C256 : IChip
{
    /// <summary>How many bytes it holds.</summary>
    public const int Size = 32 * 1024;

    /// <summary>The control pins, active low: chip enable, output enable and write enable.</summary>
    public const int Ce = 20, Oe = 22, We = 27;

    /// <summary>The supply pins.</summary>
    public const int Gnd = 14, Vcc = 28;

    /// <summary>The pins of A0 to A14, A0 first; bytes, so that the table is read in place without allocating.</summary>
    public static ReadOnlySpan<byte> AddressPins => [10, 9, 8, 7, 6, 5, 4, 3, 25, 24, 21, 23, 2, 26, 1];

    /// <summary>The pins of I/O0 to I/O7, I/O0 first.</summary>
    public static ReadOnlySpan<byte> DataPins => [11, 12, 13, 15, 16, 17, 18, 19];

    /// <summary>The data of the part, as its data file <c>parts/at28c256.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.at28c256",
        "core.part.at28c256",
        [
            new(1, "A14", PinKind.Input), new(2, "A12", PinKind.Input), new(3, "A7", PinKind.Input), new(4, "A6", PinKind.Input),
            new(5, "A5", PinKind.Input), new(6, "A4", PinKind.Input), new(7, "A3", PinKind.Input), new(8, "A2", PinKind.Input),
            new(9, "A1", PinKind.Input), new(10, "A0", PinKind.Input),
            new(11, "I/O0", PinKind.Bidirectional), new(12, "I/O1", PinKind.Bidirectional), new(13, "I/O2", PinKind.Bidirectional),
            new(14, "GND", PinKind.Ground),
            new(15, "I/O3", PinKind.Bidirectional), new(16, "I/O4", PinKind.Bidirectional), new(17, "I/O5", PinKind.Bidirectional),
            new(18, "I/O6", PinKind.Bidirectional), new(19, "I/O7", PinKind.Bidirectional),
            new(20, "CE", PinKind.Input), new(21, "A10", PinKind.Input), new(22, "OE", PinKind.Input), new(23, "A11", PinKind.Input),
            new(24, "A9", PinKind.Input), new(25, "A8", PinKind.Input), new(26, "A13", PinKind.Input), new(27, "WE", PinKind.Input),
            new(28, "VCC", PinKind.Power),
        ],
        new DipPackage(28, DipWidth.Wide),
        new Money(1000),
        drawing: new At28C256Drawing(),
        content: new ContentData(Size, erased: 0xFF));

    /// <inheritdoc/>
    public void OnInputsChanged(IChipContext context)
    {
        if (!context.Read(Ce).IsLow() || !context.Read(Oe).IsLow() || !context.Read(We).IsHigh())
        {
            Release(context);
            return;
        }

        var address = 0;
        var pins = AddressPins;
        for (var bit = 0; bit < pins.Length; bit++)
        {
            var level = context.Read(pins[bit]);
            if (level.IsHigh())
                address |= 1 << bit;
            else if (!level.IsLow())
            {
                DriveAll(context, NetValue.X);
                return;
            }
        }

        var content = context.Content;
        var value = address < content.Length ? content[address] : (byte)0xFF;
        var data = DataPins;
        for (var bit = 0; bit < data.Length; bit++)
            context.Drive(data[bit], (value >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);
    }

    /// <inheritdoc/>
    public void OnScheduledEvent(IChipContext context, int eventId) { }

    private static void Release(IChipContext context) => DriveAll(context, NetValue.Z);

    private static void DriveAll(IChipContext context, NetValue value)
    {
        var data = DataPins;
        for (var bit = 0; bit < data.Length; bit++)
            context.Drive(data[bit], value);
    }
}

/// <summary>What the <see cref="At28C256"/> draws over its package: its silkscreen, never translated.</summary>
public sealed class At28C256Drawing : IPartDrawing
{
    /// <summary>The marking on its top, as on the real chip.</summary>
    public const string Marking = "AT28C256";

    /// <summary>The line under it: speed grade, package and temperature range.</summary>
    public const string Grade = "15PU";

    private static readonly PaintColor Ink = new(0xD8, 0xD8, 0xD0);

    /// <inheritdoc/>
    public void Draw(IPainter painter)
    {
        // A wide DIP's body lies between its two rows, 600 mils apart, pin 1 at the origin and pin 28 above it.
        var pins = painter.Pins;
        var centre = new PaintPoint((pins[0].X + pins[13].X) / 2, (pins[0].Y + pins[27].Y) / 2);
        painter.Text(PaintText.Raw(Marking), new PaintPoint(centre.X, centre.Y - 50), 80, Ink, TextAlignment.Centre);
        painter.Text(PaintText.Raw(Grade), new PaintPoint(centre.X, centre.Y + 60), 56, Ink, TextAlignment.Centre);
    }
}
