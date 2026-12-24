using System.Collections.Immutable;
using RetroComputer.Modding;
using RetroComputer.Mods.Core.Cpu;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The ringing clock validation, <c>core.ringing-clock</c>: it sends nothing and reads, through the oscilloscope, a 1 MHz
/// clock on the processor's PHI2 whose every high state dips below <see cref="ClockJudge.DipVolts"/>. A trial is
/// <see cref="ClockJudge.Periods"/> periods; its metric is work units per simulated second.
/// </summary>
public sealed class RingingClockValidation : IValidation
{
    /// <summary>The id of the validation.</summary>
    public const string ValidationId = "core.ringing-clock";

    /// <inheritdoc/>
    public string Id => ValidationId;

    /// <inheritdoc/>
    public string NameKey => "core.validation.ringing-clock";

    /// <inheritdoc/>
    public string InterfacePart => Oscilloscope.Data.Id;

    /// <inheritdoc/>
    public int TrialLength => ClockJudge.Periods;

    /// <inheritdoc/>
    public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

    /// <inheritdoc/>
    public IJudge CreateJudge() => new ClockJudge(rings: true);
}

/// <summary>
/// The clean clock validation, <c>core.clean-clock</c>: the same as the <see cref="RingingClockValidation"/>, for a clock
/// none of whose high states dips below <see cref="ClockJudge.DipVolts"/>.
/// </summary>
public sealed class CleanClockValidation : IValidation
{
    /// <summary>The id of the validation.</summary>
    public const string ValidationId = "core.clean-clock";

    /// <inheritdoc/>
    public string Id => ValidationId;

    /// <inheritdoc/>
    public string NameKey => "core.validation.clean-clock";

    /// <inheritdoc/>
    public string InterfacePart => Oscilloscope.Data.Id;

    /// <inheritdoc/>
    public int TrialLength => ClockJudge.Periods;

    /// <inheritdoc/>
    public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

    /// <inheritdoc/>
    public IJudge CreateJudge() => new ClockJudge(rings: false);
}

/// <summary>
/// The judge of the two clock validations. It reads one channel of the oscilloscope: one whose tip is planted on the strip
/// of the processor's PHI2 (<see cref="IInterfacePart.SharesStrip"/>), with its ground on 0 V at most 2 cm from the tip;
/// farther, the lead distorts what is measured and nothing counts.
/// </summary>
/// <remarks>
/// <para>
/// A work unit is a rising edge a period of <see cref="PeriodNanoseconds"/> after the one before, within 1 %, whose high
/// state dips below <see cref="DipVolts"/> (ringing) or does not (clean), as the instrument measures it, through its
/// bandwidth. The first good rise opens the trial. Any other rise, a channel no longer fit to read, or no rise for
/// <see cref="SilenceNanoseconds"/>, breaks it. A clock slower than that keeps the gap on its frequency: its silence counts
/// from two of its periods.
/// </para>
/// <para>
/// The period before the first rise seen since the judge was made, or since a silence, spans a change of the build or a
/// stop of the clock: it is not checked.
/// </para>
/// </remarks>
public sealed class ClockJudge(bool rings) : IJudge
{
    /// <summary>How many periods make a trial.</summary>
    public const int Periods = 1000;

    /// <summary>The level a high state dips below when the clock rings.</summary>
    public const double DipVolts = 4.75;

    /// <summary>The period of a 1 MHz clock, and how far from it one may be.</summary>
    public const long PeriodNanoseconds = 1000, ToleranceNanoseconds = 10;

    /// <summary>How long without a rise before the clock is said missing.</summary>
    public const long SilenceNanoseconds = 10_000_000;

    /// <summary>The gaps it keeps: what it compared.</summary>
    public const string ProbeGap = "core.clock.gap.probe", GroundGap = "core.clock.gap.ground",
        FarGroundGap = "core.clock.gap.ground-far", NoClockGap = "core.clock.gap.no-clock",
        FrequencyGap = "core.clock.gap.frequency", RingingGap = "core.clock.gap.ringing", NoDipGap = "core.clock.gap.no-dip";

    private const double MillimetresPerMil = 0.0254;
    private const int None = -1;

    private static readonly ImmutableArray<Channel> Channels = [new(Oscilloscope.Tip1, "ch1"), new(Oscilloscope.Tip2, "ch2")];

    /// <summary>Whether each channel's tip is on the strip of PHI2: the build cannot change under a judge.</summary>
    private readonly bool[] _onClock = new bool[2];

    private int _channel;
    private double _rises;
    private long _since;
    private bool _seenRise, _silent, _open;
    private string? _unfit;

    /// <inheritdoc/>
    public void Begin(IJudgeContext context)
    {
        for (var c = 0; c < Channels.Length; c++)
            _onClock[c] = context.SharesStrip(Channels[c].Tip, W65C02S.Data.Id, W65C02SPins.PHI2);
        _channel = None;
        _unfit = null;
        _open = false;
        Observe(context);
    }

    /// <inheritdoc/>
    public void Observe(IJudgeContext context)
    {
        var reading = context.Reading;
        var channel = Choose(reading, out var unfit);
        if (channel == None)
        {
            _channel = None;
            if (unfit.Key == _unfit) return;
            _unfit = unfit.Key;
            Break(context, unfit);
            return;
        }

        var fields = Channels[channel];
        if (channel != _channel)
        {
            (_channel, _unfit) = (channel, null);
            (_rises, _since) = (reading[fields.Rises], context.Now);
            _seenRise = _silent = false;
            return;
        }

        var period = reading[fields.Period];
        if (reading[fields.Rises] == _rises)
        {
            var limit = Math.Max(SilenceNanoseconds, _seenRise ? 2 * (long)period : 0);
            if (_silent || context.Now - _since < limit) return;
            _silent = true;
            _seenRise = false;
            Break(context, new Gap(NoClockGap, SilenceNanoseconds / 1_000_000, (context.Now - _since) / 1_000_000));
            return;
        }

        var seenRise = _seenRise;
        (_rises, _since, _seenRise, _silent) = (reading[fields.Rises], context.Now, true, false);
        var dip = reading[fields.Dip];
        if (seenRise && Math.Abs(period - PeriodNanoseconds) > ToleranceNanoseconds)
            Break(context, new Gap(FrequencyGap, 1_000_000_000 / PeriodNanoseconds, (long)Math.Round(1e9 / period)));
        else if (dip < DipVolts != rings)
            Break(context, new Gap(rings ? NoDipGap : RingingGap, (long)(DipVolts * 1000), (long)Math.Round(dip * 1000)));
        else if (_open)
            context.WorkUnit();
        else
        {
            _open = true;
            context.StartTrial();
        }
    }

    private void Break(IJudgeContext context, in Gap gap)
    {
        _open = false;
        context.Break(gap);
    }

    /// <summary>The first channel fit to judge, or none and why: the nearest to being fit of the channels says it.</summary>
    private int Choose(ReadOnlySpan<double> reading, out Gap unfit)
    {
        unfit = new Gap(ProbeGap, W65C02SPins.PHI2, 0);
        for (var c = 0; c < Channels.Length; c++)
        {
            if (!_onClock[c]) continue;
            var span = reading[Channels[c].Span];
            if (span < 0 || reading[Channels[c].Grounded] == 0)
            {
                if (unfit.Key == ProbeGap)
                    unfit = new Gap(GroundGap, 1, 0);
            }
            else if (span > StepResponse.ShortGroundMils)
            {
                unfit = new Gap(FarGroundGap, (long)Math.Round(StepResponse.ShortGroundMils * MillimetresPerMil), (long)Math.Round(span * MillimetresPerMil));
            }
            else
            {
                return c;
            }
        }
        return None;
    }

    /// <summary>A channel: its tip's pin and where its reading is.</summary>
    private readonly record struct Channel(int Tip, int Rises, int Period, int Dip, int Span, int Grounded)
    {
        public Channel(int tip, string id)
            : this(tip, Offset(id, "rises"), Offset(id, "period"), Offset(id, "dip"), Offset(id, "span"), Offset(id, "grounded"))
        {
        }

        private static int Offset(string channel, string field) => Oscilloscope.Reading.Offset($"{channel}-{field}");
    }
}
