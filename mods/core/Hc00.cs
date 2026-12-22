using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The 74HC00, <c>core.74hc00</c>: four two-input NAND gates in a narrow 14-pin DIP, with the standard pinout, VCC on
/// pin 14 and GND on pin 7. Each output is strong and follows its inputs at once, settled with no delay: 0 when both
/// inputs are 1, otherwise 1. Without power its outputs are released (the engine does it).
/// </summary>
/// <remarks>
/// A 0 on either input gives 1 whatever the other. Otherwise an input at no level, <see cref="NetValue.Z"/> or
/// <see cref="NetValue.X"/>, gives <see cref="NetValue.X"/>. In the engine a floating input never reads
/// <see cref="NetValue.Z"/>: it reads noise drawn from the seed, so the gate's output is noisy and the same for the same
/// seed.
/// </remarks>
public sealed class Hc00 : IChip
{
    /// <summary>The supply pins.</summary>
    public const int Gnd = 7, Vcc = 14;

    /// <summary>The first input of gates 1 to 4.</summary>
    public static ReadOnlySpan<byte> InputA => [1, 4, 9, 12];

    /// <summary>The second input of gates 1 to 4.</summary>
    public static ReadOnlySpan<byte> InputB => [2, 5, 10, 13];

    /// <summary>The output of gates 1 to 4.</summary>
    public static ReadOnlySpan<byte> Output => [3, 6, 8, 11];

    /// <summary>The data of the part, as its data file <c>parts/74hc00.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.74hc00",
        "core.part.74hc00",
        [
            new(1, "1A", PinKind.Input), new(2, "1B", PinKind.Input), new(3, "1Y", PinKind.PushPull),
            new(4, "2A", PinKind.Input), new(5, "2B", PinKind.Input), new(6, "2Y", PinKind.PushPull),
            new(7, "GND", PinKind.Ground),
            new(8, "3Y", PinKind.PushPull), new(9, "3A", PinKind.Input), new(10, "3B", PinKind.Input),
            new(11, "4Y", PinKind.PushPull), new(12, "4A", PinKind.Input), new(13, "4B", PinKind.Input),
            new(14, "VCC", PinKind.Power),
        ],
        new DipPackage(14, DipWidth.Narrow),
        new Money(50),
        drawing: new Hc00Drawing());

    /// <inheritdoc/>
    public void OnInputsChanged(IChipContext context)
    {
        for (var gate = 0; gate < 4; gate++)
            context.Drive(Output[gate], Nand(context.Read(InputA[gate]), context.Read(InputB[gate])));
    }

    /// <inheritdoc/>
    public void OnScheduledEvent(IChipContext context, int eventId) { }

    /// <summary>The NAND rule, shared with the single gate <see cref="Hc1G00"/>.</summary>
    internal static NetValue Nand(NetValue a, NetValue b)
    {
        if (a.IsLow() || b.IsLow()) return NetValue.Strong1;
        if (a.IsHigh() && b.IsHigh()) return NetValue.Strong0;
        return NetValue.X;
    }
}

/// <summary>What the <see cref="Hc00"/> draws over its package: its silkscreen, never translated.</summary>
public sealed class Hc00Drawing : IPartDrawing
{
    /// <summary>The marking on its top, as on the real chip.</summary>
    public const string Marking = "74HC00";

    private static readonly PaintColor Ink = new(0xD8, 0xD8, 0xD0);

    /// <inheritdoc/>
    public void Draw(IPainter painter)
    {
        // A narrow DIP's body lies between its two rows, 300 mils apart, pin 1 at the origin and pin 14 above it.
        var pins = painter.Pins;
        var centre = new PaintPoint((pins[0].X + pins[6].X) / 2, (pins[0].Y + pins[13].Y) / 2);
        painter.Text(PaintText.Raw(Marking), new PaintPoint(centre.X, centre.Y), 60, Ink, TextAlignment.Centre);
    }
}
