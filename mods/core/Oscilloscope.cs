using System.Collections.Immutable;
using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The oscilloscope, <c>core.oscilloscope</c>: two channels, each read by its probe, drawn over time. It only reads: its
/// probes' ends are passive pins. It runs on its own mains lead, so it works as soon as the workbench is switched on.
/// </summary>
/// <remarks>
/// <para>
/// A capture is <see cref="Columns"/> columns, a tenth of them a division, each keeping the lowest and highest voltage in it.
/// It starts where the source channel crosses the trigger level in the chosen direction, the crossing placed where the
/// trigger position says. Auto also captures with no crossing for <see cref="AutoNanoseconds"/>; Single holds its one capture
/// until armed again. At least <see cref="HoldOffNanoseconds"/> pass between two captures. A slow time base just chosen knows
/// nothing of the time before: no capture starts before the change, so a crossing too soon after it is let pass.
/// </para>
/// <para>
/// Its reading (<see cref="Reading"/>): <c>capture</c>, how many captures since power-on; <c>state</c>
/// (<see cref="Waiting"/>, <see cref="Triggered"/>, <see cref="Running"/>, <see cref="Held"/>); <c>column-ns</c> and
/// <c>trigger-column</c> (−1 with no crossing) of the capture. For each channel <c>chN-</c>: <c>min</c> and <c>max</c>, the
/// columns in volts; <c>frequency</c> (Hz, 0 unknown), <c>rise</c> (ns, of the last rising edge), <c>highest</c>,
/// <c>lowest</c>, <c>captured-dip</c> and <c>captured-grounded</c>, taken at each capture and held with its image; and, at
/// each edge, <c>rises</c> counted, <c>period</c> (ns) between the last two, <c>dip</c>, the volts the last rising edge fell
/// back to, <c>span</c> (mils, −1 unplaced) and <c>grounded</c>.
/// </para>
/// </remarks>
public sealed class Oscilloscope : IChip
{
    /// <summary>The pins of the probes' ends.</summary>
    public const int Tip1 = 1, Ground1 = 2, Tip2 = 3, Ground2 = 4;

    /// <summary>The controls, by index.</summary>
    public const int TimeBase = 0, Scale1 = 1, Scale2 = 2, TriggerSource = 3, TriggerEdge = 4, TriggerMode = 5,
        Position1 = 6, Position2 = 7, TriggerLevel = 8, TriggerPosition = 9, Arm = 10, Shown1 = 11, Shown2 = 12;

    /// <summary>The trigger modes.</summary>
    public const int Auto = 0, Normal = 1, Single = 2;

    /// <summary>What <c>state</c> says.</summary>
    public const int Waiting = 0, Triggered = 1, Running = 2, Held = 3;

    /// <summary>How many columns a capture has, and how many divisions across and up the screen has.</summary>
    public const int Columns = 500, DivisionsAcross = 10, DivisionsUp = 8;

    public const long HoldOffNanoseconds = 10_000_000, AutoNanoseconds = 50_000_000;

    /// <summary>The level a rise is counted at, for the frequency.</summary>
    private const double CountingVolts = 2.5;

    /// <summary>The first time base whose columns are marked edge by edge: 100 µs a division.</summary>
    private const int FirstSlowTimeBase = 15;

    private const int TickEvent = -1;

    /// <summary>The nanoseconds a division stands for, at each position of the time base: 1-2-5 from 1 ns to 5 ms.</summary>
    public static ImmutableArray<long> NanosecondsPerDivision { get; } =
    [
        1, 2, 5, 10, 20, 50, 100, 200, 500,
        1_000, 2_000, 5_000, 10_000, 20_000, 50_000, 100_000, 200_000, 500_000,
        1_000_000, 2_000_000, 5_000_000,
    ];

    /// <summary>The volts a division stands for, at each position of a channel's scale.</summary>
    public static ImmutableArray<double> VoltsPerDivision { get; } = [0.5, 1, 2, 5];

    /// <summary>The volts of each position of the trigger level's knob.</summary>
    public const double VoltsPerLevelStep = 0.05;

    /// <summary>How many divisions up each position of a channel's position knob puts its 0 V.</summary>
    public const double DivisionsPerPositionStep = 0.1;

    /// <summary>The layout of its reading.</summary>
    public static ReadingLayout Reading { get; } = Layout();

    private const int CaptureOffset = 0, StateOffset = 1, ColumnOffset = 2, TriggerColumnOffset = 3, ChannelsOffset = 4;
    private const int Low = 0, High = Columns, Frequency = 2 * Columns, Rise = Frequency + 1, Highest = Frequency + 2,
        Lowest = Frequency + 3, Rises = Frequency + 4, Period = Frequency + 5, Dip = Frequency + 6, SpanField = Frequency + 7,
        Grounded = Frequency + 8, CapturedDip = Frequency + 9, CapturedGrounded = Frequency + 10, ChannelSize = Frequency + 11;

    private static ReadingLayout Layout()
    {
        List<ReadingField> fields =
        [
            new("capture", ReadingFieldKind.Number, 1), new("state", ReadingFieldKind.Number, 1),
            new("column-ns", ReadingFieldKind.Number, 1), new("trigger-column", ReadingFieldKind.Number, 1),
        ];
        foreach (var channel in (ReadOnlySpan<string>)["ch1", "ch2"])
        {
            fields.Add(new($"{channel}-min", ReadingFieldKind.Number, Columns));
            fields.Add(new($"{channel}-max", ReadingFieldKind.Number, Columns));
            foreach (var name in (ReadOnlySpan<string>)["frequency", "rise", "highest", "lowest", "rises", "period", "dip", "span", "grounded", "captured-dip", "captured-grounded"])
                fields.Add(new($"{channel}-{name}", ReadingFieldKind.Number, 1));
        }
        return new ReadingLayout(fields);
    }

    /// <summary>The data of the part, as its data file <c>parts/oscilloscope.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.oscilloscope",
        "core.part.oscilloscope",
        [
            new(Tip1, "CH1", PinKind.Passive), new(Ground1, "GND1", PinKind.Passive),
            new(Tip2, "CH2", PinKind.Passive), new(Ground2, "GND2", PinKind.Passive),
        ],
        OscilloscopeDrawing.Case,
        new Money(10000),
        grades:
        [
            new GradeData("100-mhz", "core.part.oscilloscope.grade.100-mhz", new Money(10000))
            {
                Quantities = [new GradeQuantity("bandwidth", 100, "MHz")],
            },
            new GradeData("200-mhz", "core.part.oscilloscope.grade.200-mhz", new Money(25000))
            {
                Quantities = [new GradeQuantity("bandwidth", 200, "MHz")],
            },
        ],
        controls: OscilloscopeDrawing.Controls(),
        reading: Reading,
        drawing: new OscilloscopeDrawing(),
        isEquipment: true,
        probes:
        [
            new ProbeData("ch1", "core.part.oscilloscope.probe-1", Tip1, Ground1),
            new ProbeData("ch2", "core.part.oscilloscope.probe-2", Tip2, Ground2),
        ]);

    private readonly OscilloscopeChannel[] _channels = [new(), new()];
    private readonly bool[] _grounded = new bool[2];
    private readonly long[] _lastRise = new long[2];
    private readonly double[] _riseNanoseconds = new double[2];

    /// <summary>The number of the capture on its way; an event of an older one is ignored.</summary>
    private int _capture;
    private bool _pending, _held, _armDown;
    private double _start;
    private int _triggerColumn;
    private long _lastCapture;

    /// <summary>How far back the channels can draw what their probes read: before it, a slow time base just chosen knows nothing.</summary>
    private double _historyStart;

    private static double ColumnNanoseconds(IChipContext context) =>
        NanosecondsPerDivision[context.Control(TimeBase)] * (double)DivisionsAcross / Columns;

    // Asked at every edge: a lookup that walks the grade's list by index, as a foreach over it would allocate.
    private static double Bandwidth(IChipContext context) => context.Grade?.Quantity("bandwidth")?.Value ?? 100;

    private static int TipPin(int probe) => probe == 0 ? Tip1 : Tip2;

    private static Span<double> Of(IChipContext context, int probe) => context.Reading.Slice(ChannelsOffset + probe * ChannelSize, ChannelSize);

    /// <inheritdoc/>
    public void OnPowerOn(IChipContext context)
    {
        context.Reading.Clear();
        for (var probe = 0; probe < _channels.Length; probe++)
        {
            _channels[probe].Clear();
            _grounded[probe] = false;
            _lastRise[probe] = -1;
            _riseNanoseconds[probe] = 0;
            Of(context, probe)[SpanField] = -1;
        }
        _held = _pending = _armDown = false;
        _lastCapture = -HoldOffNanoseconds;
        // It drew nothing before it was switched on: the screen's 0 V there is true.
        _historyStart = double.MinValue;
        context.Reading[TriggerColumnOffset] = -1;
        UseTimeBase(context);
        context.Schedule(AutoNanoseconds, TickEvent);
    }

    private void UseTimeBase(IChipContext context)
    {
        var columns = context.Control(TimeBase) >= FirstSlowTimeBase ? ColumnNanoseconds(context) : 0;
        foreach (var channel in _channels)
            channel.UseColumns(columns, context.Now);
    }

    /// <inheritdoc/>
    public void OnInputsChanged(IChipContext context)
    {
        // A ground that comes or goes under its probe: the channel reads 0 V without one.
        for (var probe = 0; probe < _channels.Length; probe++)
        {
            var grounded = context.ProbeSpanMils(probe) >= 0 && context.ProbeIsGrounded(probe);
            if (grounded == _grounded[probe]) continue;
            _grounded[probe] = grounded;
            Of(context, probe)[Grounded] = grounded ? 1 : 0;
            var volts = grounded ? context.Voltage(TipPin(probe)) : 0;
            Step(context, probe, context.Now, volts, default);
        }
    }

    /// <summary>A change of level that is no edge of the signal: neither counted nor triggered on.</summary>
    private void Step(IChipContext context, int probe, long time, double volts, EdgeShape shape)
    {
        var channel = _channels[probe];
        if (volts == channel.Level) return;
        var span = Math.Max(0, context.ProbeSpanMils(probe));
        channel.Change(time, volts, channel.Response(shape, span, Bandwidth(context)));
    }

    /// <inheritdoc/>
    public void OnSignal(IChipContext context, int probe, in SignalEdge edge)
    {
        var fields = Of(context, probe);
        var span = context.ProbeSpanMils(probe);
        var grounded = span >= 0 && context.ProbeIsGrounded(probe);
        _grounded[probe] = grounded;
        fields[SpanField] = span;
        fields[Grounded] = grounded ? 1 : 0;

        var channel = _channels[probe];
        var volts = grounded ? edge.ToVolts : 0;
        if (edge.FromVolts == edge.ToVolts)
        {
            Step(context, probe, edge.Time, volts, edge.Shape);
            return;
        }
        var from = channel.Level;
        if (volts == from) return;

        var response = channel.Response(edge.Shape, Math.Max(0, span), Bandwidth(context));
        channel.Change(edge.Time, volts, response);
        if (from < CountingVolts && volts >= CountingVolts)
        {
            fields[Rises]++;
            if (_lastRise[probe] >= 0)
                fields[Period] = edge.Time - _lastRise[probe];
            _lastRise[probe] = edge.Time;
        }
        if (volts > from)
        {
            _riseNanoseconds[probe] = response.RiseNanoseconds;
            fields[Dip] = from + (volts - from) * response.Trough;
        }

        if (probe == context.Control(TriggerSource))
            Trigger(context, edge.Time, from, volts, response);
    }

    private void Trigger(IChipContext context, long time, double from, double to, StepResponse response)
    {
        if (_held || _pending || context.Now - _lastCapture < HoldOffNanoseconds) return;

        var level = context.Control(TriggerLevel) * VoltsPerLevelStep;
        var crosses = context.Control(TriggerEdge) == 0 ? from < level && to >= level : from > level && to <= level;
        if (!crosses) return;

        var column = ColumnNanoseconds(context);
        var triggerColumn = context.Control(TriggerPosition) * Columns / 100;
        var start = time + response.TimeTo((level - from) / (to - from)) - triggerColumn * column;
        // A crossing too soon after a change of time base has no true picture before it: the next one.
        if (start < _historyStart) return;
        (_triggerColumn, _start) = (triggerColumn, start);
        _pending = true;
        var end = _start + Columns * column;
        context.Schedule(Math.Max(0, (long)Math.Ceiling(end - context.Now)), ++_capture);
    }

    /// <inheritdoc/>
    public void OnScheduledEvent(IChipContext context, int eventId)
    {
        if (eventId == TickEvent)
        {
            context.Schedule(AutoNanoseconds, TickEvent);
            if (_held || _pending || context.Control(TriggerMode) != Auto || context.Now - _lastCapture < AutoNanoseconds) return;
            var column = ColumnNanoseconds(context);
            var start = context.Now - Columns * column;
            if (start < _historyStart) return;
            (_triggerColumn, _start) = (-1, start);
            Capture(context);
            return;
        }
        if (eventId != _capture || !_pending) return;
        _pending = false;
        Capture(context);
    }

    private void Capture(IChipContext context)
    {
        var column = ColumnNanoseconds(context);
        for (var probe = 0; probe < _channels.Length; probe++)
        {
            var fields = Of(context, probe);
            var low = fields.Slice(Low, Columns);
            var high = fields.Slice(High, Columns);
            _channels[probe].Render(_start, column, low, high);

            var (lowest, highest) = (double.MaxValue, double.MinValue);
            for (var k = 0; k < Columns; k++)
            {
                lowest = Math.Min(lowest, low[k]);
                highest = Math.Max(highest, high[k]);
            }
            fields[Lowest] = lowest;
            fields[Highest] = highest;
            fields[Rise] = _riseNanoseconds[probe];
            var period = fields[Period];
            var fresh = period > 0 && context.Now - _lastRise[probe] <= 2 * period + AutoNanoseconds;
            fields[Frequency] = fresh ? 1e9 / period : 0;
            (fields[CapturedDip], fields[CapturedGrounded]) = (fields[Dip], fields[Grounded]);
        }

        _lastCapture = context.Now;
        _held = context.Control(TriggerMode) == Single;
        context.Reading[CaptureOffset]++;
        context.Reading[StateOffset] = _held ? Held : _triggerColumn < 0 ? Running : Triggered;
        context.Reading[ColumnOffset] = column;
        context.Reading[TriggerColumnOffset] = _triggerColumn;
    }

    /// <inheritdoc/>
    public void OnControlChanged(IChipContext context, int control)
    {
        switch (control)
        {
            case Arm:
                var down = context.Control(Arm) != 0;
                if (down && !_armDown)
                    Rearm(context);
                _armDown = down;
                break;
            case TriggerMode:
                Rearm(context);
                break;
            case TimeBase:
                UseTimeBase(context);
                // A fast time base draws from the edges kept, which are the true history; a slow one starts over.
                _historyStart = context.Control(TimeBase) >= FirstSlowTimeBase ? context.Now : double.MinValue;
                _pending = false;
                break;
            case TriggerSource or TriggerEdge or TriggerLevel or TriggerPosition:
                _pending = false;
                break;
        }
    }

    private void Rearm(IChipContext context)
    {
        _held = _pending = false;
        _lastCapture = context.Now - HoldOffNanoseconds;
        context.Reading[StateOffset] = Waiting;
    }
}
