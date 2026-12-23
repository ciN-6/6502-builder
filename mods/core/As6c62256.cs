using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The AS6C62256, <c>core.as6c62256</c>: the Alliance Memory AS6C62256-55PCN, a 32 KiB static RAM in a wide 28-pin DIP, with
/// the pinout of the AT28C256. It has no delay, like every chip of the game. With CE and OE low and WE high it drives the byte
/// at the address on A0–A14 onto DQ0–DQ7. While CE and WE are low, whatever OE, it writes: the byte on the bus goes in at the
/// address, follows every change of the byte and, if the address moves, goes in at the new address too; its outputs are
/// released. Otherwise its outputs are released.
/// </summary>
/// <remarks>
/// <para>
/// A control pin at no level, such as <see cref="NetValue.X"/>, makes neither a read nor a write depend on it; OE is no
/// part of a write. An address or data bit at no level during a write is drawn from the Seed, bit by bit: a byte goes to one
/// address only, perhaps the wrong one. An address bit at no level during a read puts <see cref="NetValue.X"/> on every
/// output.
/// </para>
/// <para>
/// Its bytes are not <see cref="PartData.Content"/>: they belong to no build and are never saved. Each time the chip is powered
/// on, even if only its VCC pin came back, all 32,768 are drawn from the Seed.
/// </para>
/// </remarks>
public sealed class As6c62256 : IChip
{
    /// <summary>How many bytes it holds.</summary>
    public const int Size = 32 * 1024;

    /// <summary>The control pins, active low: chip enable, output enable and write enable.</summary>
    public const int Ce = 20, Oe = 22, We = 27;

    /// <summary>The supply pins.</summary>
    public const int Vss = 14, Vcc = 28;

    /// <summary>The pins of A0 to A14, A0 first; bytes, so that the table is read in place without allocating.</summary>
    public static ReadOnlySpan<byte> AddressPins => [10, 9, 8, 7, 6, 5, 4, 3, 25, 24, 21, 23, 2, 26, 1];

    /// <summary>The pins of DQ0 to DQ7, DQ0 first.</summary>
    public static ReadOnlySpan<byte> DataPins => [11, 12, 13, 15, 16, 17, 18, 19];

    /// <summary>The data of the part, as its data file <c>parts/as6c62256.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.as6c62256",
        "core.part.as6c62256",
        [
            new(1, "A14", PinKind.Input), new(2, "A12", PinKind.Input), new(3, "A7", PinKind.Input), new(4, "A6", PinKind.Input),
            new(5, "A5", PinKind.Input), new(6, "A4", PinKind.Input), new(7, "A3", PinKind.Input), new(8, "A2", PinKind.Input),
            new(9, "A1", PinKind.Input), new(10, "A0", PinKind.Input),
            new(11, "DQ0", PinKind.Bidirectional), new(12, "DQ1", PinKind.Bidirectional), new(13, "DQ2", PinKind.Bidirectional),
            new(14, "VSS", PinKind.Ground),
            new(15, "DQ3", PinKind.Bidirectional), new(16, "DQ4", PinKind.Bidirectional), new(17, "DQ5", PinKind.Bidirectional),
            new(18, "DQ6", PinKind.Bidirectional), new(19, "DQ7", PinKind.Bidirectional),
            new(20, "CE", PinKind.Input), new(21, "A10", PinKind.Input), new(22, "OE", PinKind.Input), new(23, "A11", PinKind.Input),
            new(24, "A9", PinKind.Input), new(25, "A8", PinKind.Input), new(26, "A13", PinKind.Input), new(27, "WE", PinKind.Input),
            new(28, "VCC", PinKind.Power),
        ],
        new DipPackage(28, DipWidth.Wide),
        new Money(1000),
        drawing: new As6c62256Drawing());

    private readonly byte[] _bytes = new byte[Size];

    /// <inheritdoc/>
    public void OnPowerOn(IChipContext context)
    {
        var random = context.Random;
        for (var at = 0; at < _bytes.Length; at += sizeof(ulong))
            System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(_bytes.AsSpan(at, sizeof(ulong)), random.NextUInt64());
    }

    /// <inheritdoc/>
    public void OnInputsChanged(IChipContext context)
    {
        var ce = context.Read(Ce);
        var we = context.Read(We);
        if (ce.IsLow() && we.IsLow())
        {
            DriveAll(context, NetValue.Z);
            Write(context);
        }
        else if (ce.IsLow() && we.IsHigh() && context.Read(Oe).IsLow())
            Read(context);
        else
            DriveAll(context, NetValue.Z);
    }

    /// <inheritdoc/>
    public void OnScheduledEvent(IChipContext context, int eventId) { }

    private void Read(IChipContext context)
    {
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

        var value = _bytes[address];
        var data = DataPins;
        for (var bit = 0; bit < data.Length; bit++)
            context.Drive(data[bit], (value >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);
    }

    private void Write(IChipContext context)
    {
        // A doubtful bit is drawn from the Seed: one address and one byte, whatever the doubt.
        var address = 0;
        var pins = AddressPins;
        for (var bit = 0; bit < pins.Length; bit++)
            address |= Bit(context, pins[bit]) << bit;

        var value = 0;
        var data = DataPins;
        for (var bit = 0; bit < data.Length; bit++)
            value |= Bit(context, data[bit]) << bit;

        _bytes[address] = (byte)value;
    }

    private static int Bit(IChipContext context, int pin)
    {
        var level = context.Read(pin);
        if (level.IsHigh()) return 1;
        if (level.IsLow()) return 0;
        return context.Random.NextBoolean() ? 1 : 0;
    }

    private static void DriveAll(IChipContext context, NetValue value)
    {
        var data = DataPins;
        for (var bit = 0; bit < data.Length; bit++)
            context.Drive(data[bit], value);
    }
}

/// <summary>What the <see cref="As6c62256"/> draws over its package: its silkscreen, never translated.</summary>
public sealed class As6c62256Drawing : IPartDrawing
{
    /// <summary>The marking on its top, as on the real chip.</summary>
    public const string Marking = "AS6C62256";

    /// <summary>The line under it: speed grade, package and temperature range.</summary>
    public const string Grade = "55PCN";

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
