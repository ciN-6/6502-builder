using RetroComputer.Modding;

namespace RetroComputer.Presentation.Instruments;

/// <summary>
/// The reading of the oscilloscope, decoded by the ids of its fields: <c>capture</c>, how many captures since power-on;
/// <c>state</c>; <c>column-ns</c> and <c>trigger-column</c> of the capture; and for each channel <c>chN-</c>, the columns
/// <c>min</c> and <c>max</c> in volts, <c>frequency</c> (Hz), <c>rise</c> (ns), <c>highest</c>, <c>lowest</c>, <c>period</c>
/// (ns), <c>dip</c> (V) and <c>grounded</c>, the last two live, and <c>captured-dip</c> and <c>captured-grounded</c>, held with
/// the capture's columns. Channels are counted from 0.
/// </summary>
/// <remarks>It reads the values it is given and keeps nothing: a snapshot's values last until the next one.</remarks>
public readonly ref struct OscilloscopeReading
{
    /// <summary>The part that captures.</summary>
    public const string PartId = "core.oscilloscope";

    private static readonly ChannelIds[] Ids = [new("ch1"), new("ch2")];

    private readonly ReadOnlySpan<double> _values;
    private readonly ReadingLayout _layout;

    /// <exception cref="ArgumentException">The values are too few for the layout.</exception>
    public OscilloscopeReading(ReadingLayout layout, ReadOnlySpan<double> values)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (values.Length < layout.Size)
            throw new ArgumentException($"The reading holds {layout.Size} values, not {values.Length}.", nameof(values));
        _layout = layout;
        _values = values;
    }

    public long Capture => (long)Value("capture");

    public int State => (int)Value("state");

    public double ColumnNanoseconds => Value("column-ns");

    /// <summary>The column the trigger is in; −1 for a capture with no crossing.</summary>
    public int TriggerColumn => (int)Value("trigger-column");

    public ReadOnlySpan<double> Lows(int channel) => Columns(Ids[channel].Min);

    public ReadOnlySpan<double> Highs(int channel) => Columns(Ids[channel].Max);

    public double Frequency(int channel) => Value(Ids[channel].Frequency);

    public double RiseNanoseconds(int channel) => Value(Ids[channel].Rise);

    public double Highest(int channel) => Value(Ids[channel].Highest);

    public double Lowest(int channel) => Value(Ids[channel].Lowest);

    public double PeriodNanoseconds(int channel) => Value(Ids[channel].Period);

    public double Dip(int channel) => Value(Ids[channel].Dip);

    public bool Grounded(int channel) => Value(Ids[channel].Grounded) != 0;

    /// <summary><see cref="Dip"/> as it was when the capture was taken.</summary>
    public double CapturedDip(int channel) => Value(Ids[channel].CapturedDip);

    /// <summary><see cref="Grounded"/> as it was when the capture was taken.</summary>
    public bool CapturedGrounded(int channel) => Value(Ids[channel].CapturedGrounded) != 0;

    private double Value(string field) => _values[_layout.Offset(field)];

    private ReadOnlySpan<double> Columns(string field) => _values.Slice(_layout.Offset(field), OscilloscopeScales.Columns);

    /// <summary>The ids of a channel's fields, made once: decoding a reading makes none.</summary>
    private sealed class ChannelIds(string channel)
    {
        public readonly string Min = $"{channel}-min", Max = $"{channel}-max", Frequency = $"{channel}-frequency",
            Rise = $"{channel}-rise", Highest = $"{channel}-highest", Lowest = $"{channel}-lowest", Period = $"{channel}-period",
            Dip = $"{channel}-dip", Grounded = $"{channel}-grounded", CapturedDip = $"{channel}-captured-dip",
            CapturedGrounded = $"{channel}-captured-grounded";
    }
}
