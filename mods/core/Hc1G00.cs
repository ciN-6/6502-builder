using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The 74HC1G00, <c>core.74hc1g00</c>: one two-input NAND gate on a 6-pin adapter that straddles the groove like a
/// narrow DIP. Its output is strong and follows its inputs at once, settled with no delay: 0 when both inputs are 1,
/// otherwise 1, by the rule <see cref="Hc00"/> shares. Without power its output is released (the engine does it).
/// </summary>
public sealed class Hc1G00 : IChip
{
    /// <summary>The supply pins.</summary>
    public const int Gnd = 3, Vcc = 6;

    /// <summary>The first input, pin 2.</summary>
    public const int InputA = 2;

    /// <summary>The second input, pin 1.</summary>
    public const int InputB = 1;

    /// <summary>The output, pin 4.</summary>
    public const int Output = 4;

    /// <summary>The data of the part, as its data file <c>parts/74hc1g00.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.74hc1g00",
        "core.part.74hc1g00",
        [
            new(1, "B", PinKind.Input), new(2, "A", PinKind.Input), new(3, "GND", PinKind.Ground),
            new(4, "Y", PinKind.PushPull), new(5, "NC", PinKind.NotConnected), new(6, "VCC", PinKind.Power),
        ],
        new DipPackage(6, DipWidth.Narrow),
        new Money(25),
        drawing: new Hc1G00Drawing());

    /// <inheritdoc/>
    public void OnInputsChanged(IChipContext context) =>
        context.Drive(Output, Hc00.Nand(context.Read(InputA), context.Read(InputB)));

    /// <inheritdoc/>
    public void OnScheduledEvent(IChipContext context, int eventId) { }
}

/// <summary>What the <see cref="Hc1G00"/> draws over its package: its silkscreen, never translated.</summary>
public sealed class Hc1G00Drawing : IPartDrawing
{
    /// <summary>The marking on its top.</summary>
    public const string Marking = "1G00";

    private static readonly PaintColor Ink = new(0xD8, 0xD8, 0xD0);

    /// <inheritdoc/>
    public void Draw(IPainter painter)
    {
        // The body lies between the two rows, pin 1 at the origin and pin 6 above it.
        var pins = painter.Pins;
        var centre = new PaintPoint((pins[0].X + pins[2].X) / 2, (pins[0].Y + pins[5].Y) / 2);
        painter.Text(PaintText.Raw(Marking), new PaintPoint(centre.X, centre.Y), 60, Ink, TextAlignment.Centre);
    }
}
