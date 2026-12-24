using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;

namespace RetroComputer.Presentation.Instruments;

/// <summary>
/// The reading of the Arduino Mega running the bus monitor sketch, decoded by the ids of its fields:
/// <c>count</c>, how many cycles the sketch read since power-on; <c>address</c>, <c>data</c> and <c>rw</c>, a ring of
/// the last cycles, cycle <c>k</c> (counted from 1) at index <c>(k − 1) mod</c> <see cref="RingLength"/>, R/W 1 for a
/// read and 0 for a write; <c>levels</c>, each pin's level as the board reads it, 1 or 0, and −1 for a pin the sketch
/// does not read; <c>missed</c>, a ring alongside the cycles', how many rising edges of the clock the sketch had missed
/// since power-on when it read each.
/// </summary>
/// <remarks>It reads the values it is given and keeps nothing: a snapshot's values last until the next one.</remarks>
public readonly ref struct BusMonitorReading
{
    /// <summary>The part running the bus monitor sketch.</summary>
    public const string PartId = "core.arduino-mega";

    private readonly ReadOnlySpan<double> _values;
    private readonly int _address;
    private readonly int _data;
    private readonly int _readWrite;
    private readonly int _missed;
    private readonly int _levels;

    /// <param name="layout">The layout of the part's reading.</param>
    /// <param name="values">The reading's values, as long as the layout.</param>
    /// <exception cref="ArgumentException">The layout lacks one of the fields above, or the values are too few.</exception>
    public BusMonitorReading(ReadingLayout layout, ReadOnlySpan<double> values)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (values.Length < layout.Size)
            throw new ArgumentException($"The reading holds {layout.Size} values, not {values.Length}.", nameof(values));

        _values = values;
        _address = layout.Offset("address");
        _data = layout.Offset("data");
        _readWrite = layout.Offset("rw");
        _missed = layout.Offset("missed");
        _levels = layout.Offset("levels");
        RingLength = Length(layout, "address");
        PinCount = Length(layout, "levels");
        Count = (long)values[layout.Offset("count")];
    }

    /// <summary>How many cycles the sketch read since power-on.</summary>
    public long Count { get; }

    /// <summary>How many of the last cycles the ring keeps.</summary>
    public int RingLength { get; }

    /// <summary>How many pins the board has.</summary>
    public int PinCount { get; }

    /// <summary>
    /// Cycle <paramref name="number"/>, counted from 1; only the last <see cref="RingLength"/> cycles are still in the
    /// ring.
    /// </summary>
    public BusCycle Cycle(long number)
    {
        var slot = (int)((number - 1) % RingLength);
        return new BusCycle((int)_values[_address + slot], (int)_values[_data + slot], _values[_readWrite + slot] != 0);
    }

    /// <summary>
    /// How many rising edges of the clock the sketch had missed since power-on when it read cycle
    /// <paramref name="number"/>, one still in the ring.
    /// </summary>
    public long Missed(long number) => (long)_values[_missed + (int)((number - 1) % RingLength)];

    /// <summary>The level of pin <paramref name="pin"/>, counted from 1, as the board reads it.</summary>
    public PinLevel Level(int pin) => _values[_levels + pin - 1] switch
    {
        1 => PinLevel.High,
        0 => PinLevel.Low,
        _ => PinLevel.NotRead,
    };

    /// <summary>The first Arduino Mega placed on the build, if one is.</summary>
    public static bool TryFind(Topology topology, [NotNullWhen(true)] out TopologyPart? part)
    {
        ArgumentNullException.ThrowIfNull(topology);
        foreach (var placed in topology.Parts)
        {
            if (placed.Part.PartId == PartId && placed.Data.Reading is not null)
            {
                part = placed;
                return true;
            }
        }

        part = null;
        return false;
    }

    /// <summary>The reading of <paramref name="part"/>, one of the snapshot's Arduinos, in the snapshot.</summary>
    public static BusMonitorReading Of(Snapshot snapshot, TopologyPart part)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(part);
        var layout = part.Data.Reading ?? throw new ArgumentException($"{part.Part.PartId} has no reading.", nameof(part));
        return new BusMonitorReading(layout, snapshot.Readings.Slice(part.ReadingOffset, layout.Size));
    }

    private static int Length(ReadingLayout layout, string fieldId)
    {
        foreach (var field in layout.Fields)
        {
            if (field.Id == fieldId)
                return field.Length;
        }

        throw new ArgumentException($"The reading has no field '{fieldId}'.", nameof(layout));
    }
}

/// <summary>One bus cycle the sketch read.</summary>
/// <param name="Address">A15 to A0.</param>
/// <param name="Data">D7 to D0.</param>
/// <param name="IsRead">R/W high: the processor reads.</param>
public readonly record struct BusCycle(int Address, int Data, bool IsRead)
{
    /// <summary>
    /// The line the sketch prints for it: the address bits, the data bits, then the address and the data in hexadecimal
    /// with <c>r</c> for a read or <c>W</c> for a write, <c>1110101011101010   11101010   eaea  r ea</c>. Raw
    /// identifiers, never translated.
    /// </summary>
    public string Line => string.Create(CultureInfo.InvariantCulture,
        $"{Bits(Address, 16)}   {Bits(Data, 8)}   {Address:x4}  {(IsRead ? 'r' : 'W')} {Data:x2}");

    private static string Bits(int value, int width) => Convert.ToString(value, 2).PadLeft(width, '0');
}

/// <summary>The level of a pin of an instrument, as it reads it.</summary>
public enum PinLevel
{
    /// <summary>A pin it does not read.</summary>
    NotRead,

    /// <summary>It reads a 0.</summary>
    Low,

    /// <summary>It reads a 1.</summary>
    High,
}
