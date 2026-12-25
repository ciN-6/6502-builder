using System.Collections.Immutable;
using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The Arduino Mega, <c>core.arduino-mega</c>: an instrument lying on the workbench beside the breadboard, powered by
/// its USB cable as soon as the workbench is switched on, wired by its headers. It runs one fixed sketch, the bus
/// monitor of the video: at each rising edge on pin 2, the clock, it reads A15 to A0 on the even pins 22 to 52, D7 to
/// D0 on the odd pins 39 to 53 and R/W on pin 3, and writes the cycle into its reading. Its pins are inputs: they
/// drive nothing. Pins 2, 3, 22 to 53 and GND work; the others are drawn and inert.
/// </summary>
/// <remarks>
/// <para>
/// Reading a cycle takes it <see cref="ReadNanoseconds"/>, so it cannot follow a clock much above 10 kHz. From the edge
/// it reads at until it has finished, it ignores the clock's edges, only counting them as missed, and does not look at
/// its other pins: each cycle it logs is read whole, at one edge.
/// </para>
/// <para>
/// Pins are numbered as on its silkscreen where it can be: part pin <c>n</c> is digital pin <c>n</c> for 1 to 53.
/// Digital pin 0 is part pin 54, A0 to A15 are 55 to 70, and the other pins follow (<see cref="PinNames"/>).
/// </para>
/// <para>
/// An input left floating reads noise drawn from the seed. Its GND pins, joined inside it, must be on the build's
/// ground, held by a strong 0: otherwise the board has no common reference with the build and every line the sketch
/// reads is noise. The clock still arrives, so each rising edge still logs a cycle.
/// </para>
/// <para>
/// Its reading (<see cref="Reading"/>), which the console and the Arduino's face decode: <c>count</c>, how many cycles
/// the sketch read since power-on; <c>address</c>, <c>data</c> and <c>rw</c>, a ring of the last
/// <see cref="RingLength"/> cycles, cycle <c>k</c> (counted from 1) at index <c>(k − 1) mod</c>
/// <see cref="RingLength"/>, R/W 1 for a read and 0 for a write; <c>levels</c>, each pin's level as the board reads it,
/// 1 or 0, and −1 for a pin the sketch does not read; <c>missed</c>, a ring alongside the cycles', how many rising edges
/// the sketch had missed since power-on when it read each.
/// </para>
/// </remarks>
public sealed class ArduinoMega : IChip
{
    /// <summary>The pin the sketch takes the clock from, and the one it reads R/W on.</summary>
    public const int Clock = 2, ReadWrite = 3;

    /// <summary>How many of the last cycles the reading keeps.</summary>
    public const int RingLength = 64;

    /// <summary>How many pins the board has.</summary>
    public const int PinCount = 86;

    /// <summary>How long the sketch takes to read one cycle: 100 µs, what its 26 <c>digitalRead</c> cost.</summary>
    public const long ReadNanoseconds = 100_000;

    /// <summary>Where each field of the reading starts.</summary>
    public const int CountOffset = 0, AddressOffset = 1, DataOffset = AddressOffset + RingLength,
        ReadWriteOffset = DataOffset + RingLength, LevelsOffset = ReadWriteOffset + RingLength,
        MissedOffset = LevelsOffset + PinCount;

    /// <summary>The level of a pin the sketch does not read, in the reading's <c>levels</c>.</summary>
    public const double NotRead = -1;

    /// <summary>The pins of address lines A15 down to A0: the even pins 22 to 52.</summary>
    public static ImmutableArray<int> AddressPins { get; } = Every(22, 52, 2);

    /// <summary>The pins of data lines D7 down to D0: the odd pins 39 to 53.</summary>
    public static ImmutableArray<int> DataPins { get; } = Every(39, 53, 2);

    /// <summary>Its GND pins, joined inside it.</summary>
    public static ImmutableArray<int> GroundPins { get; } = [74, 79, 80, 84, 85];

    /// <summary>The name of each pin, pin <c>n</c> at index <c>n − 1</c>, as its silkscreen says.</summary>
    public static ImmutableArray<string> PinNames { get; } =
    [
        .. Names(1, 53, ""),
        "0",
        .. Names(0, 15, "A"),
        "SCL", "SDA", "AREF", "GND", "IOREF", "RESET", "3.3V", "5V", "GND", "GND", "VIN", "5V", "5V", "GND", "GND", "NC",
    ];

    /// <summary>The layout of its reading.</summary>
    public static ReadingLayout Reading { get; } = new(
    [
        new("count", ReadingFieldKind.Number, 1),
        new("address", ReadingFieldKind.Number, RingLength),
        new("data", ReadingFieldKind.Bytes, RingLength),
        new("rw", ReadingFieldKind.Number, RingLength),
        new("levels", ReadingFieldKind.Number, PinCount),
        new("missed", ReadingFieldKind.Number, RingLength),
    ]);

    /// <summary>Its board, 4 by 2.1 inches, and where its headers sit on it, as on the real one.</summary>
    public static HeaderPackage Board { get; } = new(4000, 2100,
    [
        new PinHeader(1100, 100, HeaderDirection.Across, [71, 72, 73, 74, 13, 12, 11, 10, 9, 8]),
        new PinHeader(2100, 100, HeaderDirection.Across, [7, 6, 5, 4, 3, 2, 1, 54]),
        new PinHeader(2900, 100, HeaderDirection.Across, [14, 15, 16, 17, 18, 19, 20, 21]),
        new PinHeader(3700, 200, HeaderDirection.Down, [82, .. Every(22, 52, 2), 84]),
        new PinHeader(3800, 200, HeaderDirection.Down, [83, .. Every(23, 53, 2), 85]),
        new PinHeader(1200, 2000, HeaderDirection.Across, [86, 75, 76, 77, 78, 79, 80, 81]),
        new PinHeader(2100, 2000, HeaderDirection.Across, [55, 56, 57, 58, 59, 60, 61, 62]),
        new PinHeader(2900, 2000, HeaderDirection.Across, [63, 64, 65, 66, 67, 68, 69, 70]),
    ]);

    /// <summary>The data of the part, as its data file <c>parts/arduino-mega.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.arduino-mega",
        "core.part.arduino-mega",
        Pins(),
        Board,
        new Money(2500),
        reading: Reading,
        drawing: new ArduinoMegaDrawing(),
        isEquipment: true,
        contacts: [new ContactData(GroundPins)]);

    /// <summary>The pins the sketch reads, in the order it reads them: the clock, R/W, the address and data lines.</summary>
    private static readonly ImmutableArray<int> SketchPins = [Clock, ReadWrite, .. Every(22, 53, 1)];

    /// <summary>The events it schedules: the read of the bus, and the end of the time the read takes.</summary>
    private const int SampleBus = 0, ReadDone = 1;

    private bool _clockHigh;

    /// <summary>The simulated time the read under way ends at: the sketch is busy before it.</summary>
    private long _busyUntil;

    /// <summary>Whether an input changed during the read under way, so that the pins' levels are to be read again.</summary>
    private bool _stale;

    /// <summary>The rising edges missed since power-on, and how many had been at the edge of the read under way.</summary>
    private long _missed, _missedBeforeRead;

    /// <summary>What a pin does: the sketch's pins and GND are inputs, every other pin is inert.</summary>
    public static PinKind KindOf(int pin) =>
        pin is Clock or ReadWrite or (>= 22 and <= 53) || GroundPins.Contains(pin) ? PinKind.Input : PinKind.NotConnected;

    private static ImmutableArray<int> Every(int first, int last, int step)
    {
        var numbers = ImmutableArray.CreateBuilder<int>();
        for (var n = first; n <= last; n += step)
            numbers.Add(n);
        return numbers.ToImmutable();
    }

    private static ImmutableArray<string> Names(int first, int last, string prefix)
    {
        var names = ImmutableArray.CreateBuilder<string>();
        for (var n = first; n <= last; n++)
            names.Add(prefix + n.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return names.ToImmutable();
    }

    private static PinData[] Pins()
    {
        var pins = new PinData[PinNames.Length];
        for (var pin = 1; pin <= pins.Length; pin++)
            pins[pin - 1] = new PinData(pin, PinNames[pin - 1], KindOf(pin));
        return pins;
    }

    /// <inheritdoc/>
    public void OnPowerOn(IChipContext context)
    {
        var reading = context.Reading;
        reading.Clear();
        reading.Slice(LevelsOffset, PinCount).Fill(NotRead);
        _clockHigh = false;
        _busyUntil = 0;
        _stale = false;
        _missed = _missedBeforeRead = 0;
    }

    /// <inheritdoc/>
    public void OnInputsChanged(IChipContext context)
    {
        if (context.Now < _busyUntil)
        {
            // Busy: it looks at nothing but the clock, to count the edges it misses.
            var high = Bit(context, Clock, grounded: false) == 1;
            if (high && !_clockHigh)
                _missed++;
            _clockHigh = high;
            _stale = true;
            return;
        }

        ReadLevels(context);

        // The clock's interrupt fires on a rising edge; the sketch reads the bus once the edge has settled.
        var clockHigh = context.Reading[LevelsOffset + Clock - 1] == 1;
        if (clockHigh && !_clockHigh)
        {
            _busyUntil = context.Now + ReadNanoseconds;
            _missedBeforeRead = _missed;
            context.Schedule(0, SampleBus);
            context.Schedule(ReadNanoseconds, ReadDone);
        }
        _clockHigh = clockHigh;
    }

    /// <summary>Writes into the reading the level of each pin the sketch reads, as the board reads it now.</summary>
    private void ReadLevels(IChipContext context)
    {
        var grounded = IsGrounded(context);
        var levels = context.Reading.Slice(LevelsOffset, PinCount);
        foreach (var pin in SketchPins)
            levels[pin - 1] = Bit(context, pin, grounded);
        foreach (var pin in GroundPins)
            levels[pin - 1] = grounded ? 0 : NotRead;
        _stale = false;
    }

    /// <inheritdoc/>
    public void OnScheduledEvent(IChipContext context, int eventId)
    {
        if (eventId == ReadDone)
        {
            // Unless another read has started meanwhile, the pins show what they have become.
            if (_stale && context.Now >= _busyUntil)
            {
                ReadLevels(context);
                _clockHigh = context.Reading[LevelsOffset + Clock - 1] == 1;
            }
            return;
        }

        var grounded = IsGrounded(context);
        var address = 0;
        foreach (var pin in AddressPins)
            address = (address << 1) | Bit(context, pin, grounded);
        var data = 0;
        foreach (var pin in DataPins)
            data = (data << 1) | Bit(context, pin, grounded);

        var reading = context.Reading;
        var slot = (int)(reading[CountOffset] % RingLength);
        reading[AddressOffset + slot] = address;
        reading[DataOffset + slot] = data;
        reading[ReadWriteOffset + slot] = Bit(context, ReadWrite, grounded);
        reading[MissedOffset + slot] = _missedBeforeRead;
        reading[CountOffset]++;
    }

    /// <summary>Whether its GND, any of its GND pins, is on the build's ground: held by a strong 0.</summary>
    private static bool IsGrounded(IChipContext context)
    {
        foreach (var pin in GroundPins)
        {
            if (context.Read(pin) == NetValue.Strong0) return true;
        }
        return false;
    }

    /// <summary>
    /// What the board reads on a pin: its level, or noise drawn from the seed when it floats, has no defined level, or
    /// the board has no common ground with the build. The clock is read even then, so its edges still arrive.
    /// </summary>
    private static int Bit(IChipContext context, int pin, bool grounded)
    {
        var value = context.Read(pin);
        if ((grounded || pin == Clock) && value.IsHigh()) return 1;
        if ((grounded || pin == Clock) && value.IsLow()) return 0;
        return context.Random.NextBoolean() ? 1 : 0;
    }
}
