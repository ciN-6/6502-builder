using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The 1 MHz crystal oscillator, <c>core.crystal-oscillator-1mhz</c>: a metal can with the four corner legs of a DIP-14, 1 not
/// connected, 7 ground, 8 output, 14 supply. Powered, its output is a square wave of 1 MHz, half a period high and half low;
/// without power it is released (the engine does it). It has nothing to set.
/// </summary>
public sealed class CrystalOscillator : IChip
{
    /// <summary>The supply pins and the output.</summary>
    public const int Gnd = 7, Output = 8, Vcc = 14;

    /// <summary>Half a period of 1 MHz.</summary>
    public const long HalfPeriodNanoseconds = 500;

    /// <summary>The data of the part, as its data file <c>parts/crystal-oscillator-1mhz.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.crystal-oscillator-1mhz",
        "core.part.crystal-oscillator-1mhz",
        [
            Nc(1), Nc(2), Nc(3), Nc(4), Nc(5), Nc(6),
            new(Gnd, "GND", PinKind.Ground),
            new(Output, "OUT", PinKind.PushPull) { OutputOhms = 70, EdgeNanoseconds = 3 },
            Nc(9), Nc(10), Nc(11), Nc(12), Nc(13),
            new(Vcc, "VCC", PinKind.Power),
        ],
        new DipPackage(14, DipWidth.Narrow) { Legs = [1, Gnd, Output, Vcc] },
        new Money(250),
        drawing: new CrystalOscillatorDrawing());

    /// <summary>Bumped at each power-on: the edges planned before it no longer hold.</summary>
    private int _epoch;
    private bool _high;

    /// <inheritdoc/>
    public void OnPowerOn(IChipContext context)
    {
        _high = false;
        context.Schedule(HalfPeriodNanoseconds, ++_epoch);
    }

    /// <inheritdoc/>
    public void OnInputsChanged(IChipContext context) => context.Drive(Output, _high ? NetValue.Strong1 : NetValue.Strong0);

    /// <inheritdoc/>
    public void OnScheduledEvent(IChipContext context, int eventId)
    {
        if (eventId != _epoch) return;

        _high = !_high;
        context.Drive(Output, _high ? NetValue.Strong1 : NetValue.Strong0);
        context.Schedule(HalfPeriodNanoseconds, _epoch);
    }

    private static PinData Nc(int number) => new(number, "NC", PinKind.NotConnected);
}

/// <summary>What the <see cref="CrystalOscillator"/> draws over its package: its metal can and its marking, never translated.</summary>
public sealed class CrystalOscillatorDrawing : IPartDrawing
{
    /// <summary>The marking on the can, its frequency.</summary>
    public const string Marking = "1.000 MHz";

    private static readonly PaintColor Rim = new(0xC4, 0xC8, 0xCE);
    private static readonly PaintColor Top = new(0x52, 0x57, 0x5F);
    private static readonly PaintColor Ink = new(0xF2, 0xF2, 0xEC);

    /// <inheritdoc/>
    public void Draw(IPainter painter)
    {
        // The can lies over the two rows' legs, pin 1 at the origin and pin 14 above it.
        var pins = painter.Pins;
        var (first, last) = (pins[0], pins[CrystalOscillator.Gnd - 1]);
        var can = new PaintRectangle(first.X - 60, pins[CrystalOscillator.Vcc - 1].Y + 25, last.X - first.X + 120, first.Y - pins[CrystalOscillator.Vcc - 1].Y - 50);
        painter.Rectangle(can, Rim, new PaintStroke(Top, 8), cornerRadius: 60);
        painter.Rectangle(can.Inflate(-22), Top, cornerRadius: 40);

        // The dot beside pin 1, clear of the pin's name.
        painter.Ellipse(new PaintPoint(first.X + 75, can.Bottom - 50), 14, 14, Ink);
        painter.Text(PaintText.Raw(Marking), can.Centre, 70, Ink, TextAlignment.Centre);
    }
}
