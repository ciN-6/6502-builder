using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The W65C22S, <c>core.w65c22</c>: a versatile interface adapter in a wide 40-pin DIP, with two 8-bit ports, PA0–PA7
/// and PB0–PB7, each line an input or an output as its data direction register says. Selected when CS1 is high and CS2B
/// low, it takes RS0–RS3 as the register's number: 0 is ORB/IRB, 1 ORA/IRA, 2 DDRB, 3 DDRA. Read (R/WB high), it drives
/// the register onto D0–D7 while PHI2 is high; written (R/WB low), it takes D0–D7 on the falling edge of PHI2. Otherwise
/// it lets go of the data bus.
/// </summary>
/// <remarks>
/// <para>
/// A port line whose DDR bit is 1 is a strong output at its OR bit's level; with its DDR bit at 0 it is an input, released
/// (<see cref="NetValue.Z"/> from outside). Reading IRB gives OR for the output lines of port B and the level on the pins
/// for its inputs; reading IRA gives the level on every pin of port A. A pin at no level reads <see cref="NetValue.X"/> on
/// its data line.
/// </para>
/// <para>
/// RESB low clears DDRA, DDRB, ORA and ORB, so every port line becomes an input, and holds them there. At power-on they
/// come from the seed, as on the real chip, until the first reset.
/// </para>
/// <para>
/// Registers 4 to 15 (timers, shift register, auxiliary and peripheral control, interrupt flags and enable) wait for the
/// milestones that need them: read, they give <c>$00</c>; written, they do nothing. CA1, CA2, CB1 and CB2 are not
/// simulated, and IRQB, open-drain, never pulls low.
/// </para>
/// </remarks>
public sealed class W65C22 : IChip
{
    /// <summary>The supply pins.</summary>
    public const int Vss = 1, Vdd = 20;

    /// <summary>The control pins: read or write, the two chip selects, the clock and the reset.</summary>
    public const int Rwb = 22, Cs2b = 23, Cs1 = 24, Phi2 = 25, Resb = 34;

    /// <summary>The interrupt request, open-drain; not driven in the first milestone.</summary>
    public const int Irqb = 21;

    /// <summary>The register numbers that the first milestone simulates.</summary>
    public const int Orb = 0, Ora = 1, Ddrb = 2, Ddra = 3;

    /// <summary>The pins of PA0 to PA7, PA0 first.</summary>
    public static ReadOnlySpan<byte> PortAPins => [2, 3, 4, 5, 6, 7, 8, 9];

    /// <summary>The pins of PB0 to PB7, PB0 first.</summary>
    public static ReadOnlySpan<byte> PortBPins => [10, 11, 12, 13, 14, 15, 16, 17];

    /// <summary>The pins of D0 to D7, D0 first.</summary>
    public static ReadOnlySpan<byte> DataPins => [33, 32, 31, 30, 29, 28, 27, 26];

    /// <summary>The pins of RS0 to RS3, RS0 first.</summary>
    public static ReadOnlySpan<byte> RegisterSelectPins => [38, 37, 36, 35];

    /// <summary>The internal resistance of each port and control output, in ohms.</summary>
    public const double PortOhms = 50;

    /// <summary>The data of the part, as its data file <c>parts/w65c22.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.w65c22",
        "core.part.w65c22",
        [
            new(1, "VSS", PinKind.Ground),
            new(2, "PA0", PinKind.Bidirectional) { OutputOhms = PortOhms }, new(3, "PA1", PinKind.Bidirectional) { OutputOhms = PortOhms }, new(4, "PA2", PinKind.Bidirectional) { OutputOhms = PortOhms },
            new(5, "PA3", PinKind.Bidirectional) { OutputOhms = PortOhms }, new(6, "PA4", PinKind.Bidirectional) { OutputOhms = PortOhms }, new(7, "PA5", PinKind.Bidirectional) { OutputOhms = PortOhms },
            new(8, "PA6", PinKind.Bidirectional) { OutputOhms = PortOhms }, new(9, "PA7", PinKind.Bidirectional) { OutputOhms = PortOhms },
            new(10, "PB0", PinKind.Bidirectional) { OutputOhms = PortOhms }, new(11, "PB1", PinKind.Bidirectional) { OutputOhms = PortOhms }, new(12, "PB2", PinKind.Bidirectional) { OutputOhms = PortOhms },
            new(13, "PB3", PinKind.Bidirectional) { OutputOhms = PortOhms }, new(14, "PB4", PinKind.Bidirectional) { OutputOhms = PortOhms }, new(15, "PB5", PinKind.Bidirectional) { OutputOhms = PortOhms },
            new(16, "PB6", PinKind.Bidirectional) { OutputOhms = PortOhms }, new(17, "PB7", PinKind.Bidirectional) { OutputOhms = PortOhms },
            new(18, "CB1", PinKind.Bidirectional) { OutputOhms = PortOhms }, new(19, "CB2", PinKind.Bidirectional) { OutputOhms = PortOhms },
            new(20, "VDD", PinKind.Power),
            new(21, "IRQB", PinKind.OpenDrain), new(22, "R/WB", PinKind.Input), new(23, "CS2B", PinKind.Input),
            new(24, "CS1", PinKind.Input), new(25, "PHI2", PinKind.Input),
            new(26, "D7", PinKind.Bidirectional), new(27, "D6", PinKind.Bidirectional), new(28, "D5", PinKind.Bidirectional),
            new(29, "D4", PinKind.Bidirectional), new(30, "D3", PinKind.Bidirectional), new(31, "D2", PinKind.Bidirectional),
            new(32, "D1", PinKind.Bidirectional), new(33, "D0", PinKind.Bidirectional),
            new(34, "RESB", PinKind.Input),
            new(35, "RS3", PinKind.Input), new(36, "RS2", PinKind.Input), new(37, "RS1", PinKind.Input), new(38, "RS0", PinKind.Input),
            new(39, "CA2", PinKind.Bidirectional) { OutputOhms = PortOhms }, new(40, "CA1", PinKind.Input),
        ],
        new DipPackage(40, DipWidth.Wide),
        new Money(700),
        drawing: new W65C22Drawing());

    private byte _ora, _orb, _ddra, _ddrb;
    private bool _clockHigh;

    /// <summary>Powered on: the port registers come from the seed until the first reset.</summary>
    public void OnPowerOn(IChipContext context)
    {
        var random = context.Random;
        _ora = (byte)random.NextInt32(0x100);
        _orb = (byte)random.NextInt32(0x100);
        _ddra = (byte)random.NextInt32(0x100);
        _ddrb = (byte)random.NextInt32(0x100);
        _clockHigh = context.Read(Phi2).IsHigh();
    }

    /// <inheritdoc/>
    public void OnInputsChanged(IChipContext context)
    {
        var reset = context.Read(Resb).IsLow();
        if (reset)
            _ora = _orb = _ddra = _ddrb = 0;

        var clockHigh = context.Read(Phi2).IsHigh();
        var selected = !reset && context.Read(Cs1).IsHigh() && context.Read(Cs2b).IsLow();
        var readWrite = context.Read(Rwb);

        // The data bus is still the processor's on the falling edge: the chip takes it in this same round.
        if (_clockHigh && !clockHigh && selected && readWrite.IsLow())
            Write(context);
        _clockHigh = clockHigh;

        DrivePort(context, PortAPins, _ora, _ddra);
        DrivePort(context, PortBPins, _orb, _ddrb);

        if (selected && clockHigh && readWrite.IsHigh())
            DriveRegister(context);
        else
            DriveData(context, 0, 0, release: true);
    }

    /// <inheritdoc/>
    public void OnScheduledEvent(IChipContext context, int eventId) { }

    private void Write(IChipContext context)
    {
        var register = SelectedRegister(context);
        if (register < 0) return;

        var value = 0;
        var data = DataPins;
        for (var bit = 0; bit < data.Length; bit++)
        {
            if (context.Read(data[bit]).IsHigh())
                value |= 1 << bit;
        }

        switch (register)
        {
            case Orb: _orb = (byte)value; break;
            case Ora: _ora = (byte)value; break;
            case Ddrb: _ddrb = (byte)value; break;
            case Ddra: _ddra = (byte)value; break;
            // Registers 4 to 15 wait for their milestones: a write does nothing.
        }
    }

    private void DriveRegister(IChipContext context)
    {
        var register = SelectedRegister(context);
        int value, unknown = 0;
        switch (register)
        {
            case < 0:
                DriveData(context, 0, 0xFF, release: false);
                return;
            case Orb:
                (value, unknown) = ReadPins(context, PortBPins);
                value = (value & ~_ddrb) | (_orb & _ddrb);
                unknown &= ~_ddrb;
                break;
            case Ora:
                (value, unknown) = ReadPins(context, PortAPins);
                break;
            case Ddrb: value = _ddrb; break;
            case Ddra: value = _ddra; break;
            // Registers 4 to 15 wait for their milestones: they read $00.
            default: value = 0; break;
        }
        DriveData(context, value, unknown, release: false);
    }

    /// <summary>The register RS0–RS3 select, or −1 while one of them is at no level.</summary>
    private static int SelectedRegister(IChipContext context)
    {
        var register = 0;
        var pins = RegisterSelectPins;
        for (var bit = 0; bit < pins.Length; bit++)
        {
            var level = context.Read(pins[bit]);
            if (level.IsHigh())
                register |= 1 << bit;
            else if (!level.IsLow())
                return -1;
        }
        return register;
    }

    /// <summary>The levels on a port's pins, and the bits whose pin is at no level.</summary>
    private static (int Value, int Unknown) ReadPins(IChipContext context, ReadOnlySpan<byte> pins)
    {
        int value = 0, unknown = 0;
        for (var bit = 0; bit < pins.Length; bit++)
        {
            var level = context.Read(pins[bit]);
            if (level.IsHigh())
                value |= 1 << bit;
            else if (!level.IsLow())
                unknown |= 1 << bit;
        }
        return (value, unknown);
    }

    private static void DrivePort(IChipContext context, ReadOnlySpan<byte> pins, byte output, byte direction)
    {
        for (var bit = 0; bit < pins.Length; bit++)
        {
            var level = (direction >> bit & 1) == 0 ? NetValue.Z
                : (output >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0;
            context.Drive(pins[bit], level);
        }
    }

    private static void DriveData(IChipContext context, int value, int unknown, bool release)
    {
        var data = DataPins;
        for (var bit = 0; bit < data.Length; bit++)
        {
            var level = release ? NetValue.Z
                : (unknown >> bit & 1) != 0 ? NetValue.X
                : (value >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0;
            context.Drive(data[bit], level);
        }
    }
}

/// <summary>What the <see cref="W65C22"/> draws over its package: its silkscreen, never translated.</summary>
public sealed class W65C22Drawing : IPartDrawing
{
    /// <summary>The marking on its top, as on the real chip.</summary>
    public const string Marking = "W65C22S6TPG-14";

    /// <summary>The maker's name under it.</summary>
    public const string Maker = "WDC";

    private static readonly PaintColor Ink = new(0xD8, 0xD8, 0xD0);

    /// <inheritdoc/>
    public void Draw(IPainter painter)
    {
        // A wide DIP's body lies between its two rows, 600 mils apart, pin 1 at the origin and pin 40 above it.
        var pins = painter.Pins;
        var centre = new PaintPoint((pins[0].X + pins[19].X) / 2, (pins[0].Y + pins[39].Y) / 2);
        painter.Text(PaintText.Raw(Maker), new PaintPoint(centre.X, centre.Y - 60), 64, Ink, TextAlignment.Centre);
        painter.Text(PaintText.Raw(Marking), new PaintPoint(centre.X, centre.Y + 50), 72, Ink, TextAlignment.Centre);
    }
}
