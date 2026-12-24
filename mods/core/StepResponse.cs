using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// What the oscilloscope draws of one edge, from 0 before it to 1 once settled, kept as a table: the signal at the probe's
/// tip (<see cref="EdgeShape"/>), through the bandwidth of the instrument, and, with the probe's ground planted far off, through
/// the loop its own lead makes. Built in buffers made once; reading it allocates nothing.
/// </summary>
internal sealed class StepResponse
{
    private const int Length = 2048;

    /// <summary>How far apart tip and ground may be before the lead distorts what is drawn: 2 cm.</summary>
    public const double ShortGroundMils = 787;

    // The probe's own loop with a long ground: values of the game, to tune.
    private const double NanohenriesPerExtraMillimetre = 5, ProbeFarads = 12e-12, ProbeOhms = 50;

    private readonly double[] _table = new double[Length];
    private double _step;

    private EdgeShape _shape;
    private double _span, _bandwidth;
    private bool _built;

    /// <summary>How long it takes to settle, in nanoseconds: past it the response is 1.</summary>
    public double DurationNanoseconds { get; private set; }

    /// <summary>The highest it reaches, and when; 1 when it never overshoots.</summary>
    public double Peak { get; private set; }

    public double PeakAt { get; private set; }

    /// <summary>The lowest it falls back to after passing 1, and when; 1 when it never does.</summary>
    public double Trough { get; private set; }

    public double TroughAt { get; private set; }

    /// <summary>From 10 to 90 %, in nanoseconds.</summary>
    public double RiseNanoseconds { get; private set; }

    /// <summary>Whether it is the response for this edge, span and bandwidth.</summary>
    public bool Is(in EdgeShape shape, double spanMils, double bandwidthMegahertz) =>
        _built && _shape == shape && _span == Span(spanMils) && _bandwidth == bandwidthMegahertz;

    private static double Span(double spanMils) => Math.Max(spanMils, ShortGroundMils);

    public void Build(in EdgeShape shape, double spanMils, double bandwidthMegahertz)
    {
        (_shape, _span, _bandwidth, _built) = (shape, Span(spanMils), bandwidthMegahertz, true);

        // Long enough for it to have settled: twice as long until its end no longer moves.
        var duration = Math.Max(40, 3 * shape.RiseNanoseconds / 0.8);
        for (var attempt = 0; ; attempt++)
        {
            Sample(duration);
            if (attempt >= 8 || IsSettled()) break;
            duration *= 2;
        }
        Measure();
    }

    private void Sample(double duration)
    {
        DurationNanoseconds = duration;
        _step = duration / (Length - 1);
        _shape.Sample(_table, _step);

        // The bandwidth: one pole.
        var gain = 1 - Math.Exp(-_step / (1000 / (2 * Math.PI * _bandwidth)));
        var (before, output) = (0.0, 0.0);
        for (var i = 1; i < Length; i++)
        {
            var input = _table[i];
            output += gain * ((before + input) / 2 - output);
            before = input;
            _table[i] = output;
        }

        var extra = (_span - ShortGroundMils) * 0.0254;
        if (extra <= 0) return;

        // A second order stage, integrated by the trapezoidal rule, which never blows up.
        var seconds = _step * 1e-9;
        var a = seconds / (2 * NanohenriesPerExtraMillimetre * 1e-9 * extra);
        var b = seconds / (2 * ProbeFarads);
        var (current, volts, last) = (0.0, 0.0, 0.0);
        for (var i = 1; i < Length; i++)
        {
            var input = _table[i];
            var next = (current * (1 - a * ProbeOhms - a * b) + a * (last + input - 2 * volts)) / (1 + a * ProbeOhms + a * b);
            volts += b * (current + next);
            current = next;
            last = input;
            _table[i] = volts;
        }
    }

    private bool IsSettled()
    {
        for (var i = Length - Length / 8; i < Length; i++)
        {
            if (Math.Abs(_table[i] - 1) > 0.002) return false;
        }
        return true;
    }

    private void Measure()
    {
        (Peak, PeakAt, Trough, TroughAt) = (1, 0, 1, 0);
        double tenth = -1, ninetieth = -1;
        var passed = false;
        for (var i = 1; i < Length; i++)
        {
            var value = _table[i];
            if (tenth < 0 && value >= 0.1) tenth = Crossing(i, 0.1);
            if (ninetieth < 0 && value >= 0.9) ninetieth = Crossing(i, 0.9);
            if (value > 1.0005) passed = true;
            if (value > Peak)
                (Peak, PeakAt) = (value, i * _step);
            if (passed && value < Trough)
                (Trough, TroughAt) = (value, i * _step);
        }
        RiseNanoseconds = tenth < 0 || ninetieth < 0 ? 0 : ninetieth - tenth;
    }

    private double Crossing(int index, double level) =>
        (index - 1 + (level - _table[index - 1]) / (_table[index] - _table[index - 1])) * _step;

    /// <summary>When it first reaches a share of the swing, in nanoseconds; 0 for one it starts past.</summary>
    public double TimeTo(double level)
    {
        for (var i = 1; i < Length; i++)
        {
            if (_table[i] >= level) return Crossing(i, level);
        }
        return DurationNanoseconds;
    }

    /// <summary>Its value some nanoseconds after the edge started.</summary>
    public double At(double nanoseconds)
    {
        if (nanoseconds <= 0) return 0;
        if (nanoseconds >= DurationNanoseconds) return 1;
        var at = nanoseconds / _step;
        var i = (int)at;
        if (i >= Length - 1) return _table[Length - 1];
        return _table[i] + (at - i) * (_table[i + 1] - _table[i]);
    }
}
