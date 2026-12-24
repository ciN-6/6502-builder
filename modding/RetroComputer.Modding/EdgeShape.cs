namespace RetroComputer.Modding;

/// <summary>
/// What an edge looks like at the end of the way it takes: the one model of a long wire, which the engine asks whether an
/// edge is felt and an oscilloscope asks for its curve (ADR-0002, Docs/research/parasites-1mhz.md §4). A ramp that goes
/// from 10 to 90 % in <see cref="RiseNanoseconds"/> feeds, through <see cref="Ohms"/>, a series inductance and a
/// capacitance to ground, both growing with <see cref="PathMils"/>. A falling edge is the same curve upside down. With no
/// wire there is no inductance and nothing rings; with no resistance, a perfect output, the signal follows the ramp.
/// Nothing here allocates.
/// </summary>
/// <param name="RiseNanoseconds">How long the source's edge lasts, from 10 to 90 %.</param>
/// <param name="Ohms">The source's internal resistance; 0 for a perfect one.</param>
/// <param name="PathMils">How long the wires from the source are, in thousandths of an inch.</param>
public readonly record struct EdgeShape(double RiseNanoseconds, double Ohms, double PathMils)
{
    // A 22 AWG wire (0.32 mm in radius) 5 mm above its ground, in a medium of effective permittivity 1.5.
    private const double HenriesPerMil = 0.2e-9 * 3.4420193761824103 * 0.0254;   // 0.2 nH/mm × ln(2h/r)
    private const double FaradsPerMil = 2 * Math.PI * 8.8541878128e-12 * 1.5 / 3.4412 * 0.0254e-3;   // 2π ε0 εeff / acosh(h/r)

    /// <summary>What two pins and two strips add to the wire's capacitance: a value of the game, the one that sets where a long wire starts to be felt.</summary>
    private const double FixedFarads = 10.5e-12;

    /// <summary>
    /// The lowest the signal falls back to after it first passed its final level, as a share of the whole swing: 1 when it
    /// never does.
    /// </summary>
    public double LowestAfterPeak()
    {
        var response = new Response(this);
        if (response.PeriodNanoseconds == 0) return 1;

        var step = response.PeriodNanoseconds / 400;
        var end = response.RampNanoseconds + 3 * response.PeriodNanoseconds;
        var passed = false;
        var lowest = 1.0;
        for (var i = 1; i * step <= end; i++)
        {
            var value = response.At(i * step);
            if (!passed)
                passed = value > 1 + 1e-6;
            else
                lowest = Math.Min(lowest, value);
        }
        return lowest;
    }

    /// <summary>
    /// The signal from the start of the edge, as a share of the swing from 0 towards 1: <c>into[i]</c> is its value
    /// <c>i × stepNanoseconds</c> after the source started to move.
    /// </summary>
    public void Sample(Span<double> into, double stepNanoseconds)
    {
        var response = new Response(this);
        for (var i = 0; i < into.Length; i++)
            into[i] = response.At(i * stepNanoseconds);
    }

    /// <summary>The closed form of the model's answer to a ramp, in nanoseconds.</summary>
    private readonly struct Response
    {
        private readonly double _resistanceTime;   // R C, when there is no inductance
        private readonly double _omega;            // natural pulsation, radians per ns; 0 with no inductance
        private readonly double _zeta;

        public Response(EdgeShape shape)
        {
            RampNanoseconds = Math.Max(shape.RiseNanoseconds / 0.8, 1e-3);
            _resistanceTime = 0;
            _omega = 0;
            _zeta = 0;
            PeriodNanoseconds = 0;
            if (!(shape.Ohms > 0)) return;

            var farads = FixedFarads + Math.Max(0, shape.PathMils) * FaradsPerMil;
            var henries = Math.Max(0, shape.PathMils) * HenriesPerMil;
            if (henries == 0)
            {
                _resistanceTime = shape.Ohms * farads * 1e9;
                return;
            }

            _omega = 1e-9 / Math.Sqrt(henries * farads);
            _zeta = shape.Ohms / 2 * Math.Sqrt(farads / henries);
            // Critical damping has no closed form of this shape: a hair beside it does.
            if (Math.Abs(_zeta - 1) < 1e-6)
                _zeta = 1 + 1e-6;
            if (_zeta < 1)
                PeriodNanoseconds = 2 * Math.PI / (_omega * Math.Sqrt(1 - _zeta * _zeta));
        }

        public double RampNanoseconds { get; }

        /// <summary>The period it rings at; 0 when it does not.</summary>
        public double PeriodNanoseconds { get; }

        /// <summary>The ramp is the difference of two endless ones, the second starting as it ends.</summary>
        public double At(double time) => (OfEndlessRamp(time) - OfEndlessRamp(time - RampNanoseconds)) / RampNanoseconds;

        private double OfEndlessRamp(double time)
        {
            if (time <= 0) return 0;
            if (_omega == 0)
                return _resistanceTime == 0 ? time : time - _resistanceTime * (1 - Math.Exp(-time / _resistanceTime));

            var lag = 2 * _zeta / _omega;
            if (_zeta < 1)
            {
                var damped = _omega * Math.Sqrt(1 - _zeta * _zeta);
                var sine = (2 * _zeta * _zeta - 1) / damped;
                return time - lag + Math.Exp(-_zeta * _omega * time) * (lag * Math.Cos(damped * time) + sine * Math.Sin(damped * time));
            }

            var spread = _omega * Math.Sqrt(_zeta * _zeta - 1);
            var other = (2 * _zeta * _zeta - 1) / spread;
            return time - lag + (lag + other) / 2 * Math.Exp(-(_zeta * _omega - spread) * time)
                + (lag - other) / 2 * Math.Exp(-(_zeta * _omega + spread) * time);
        }
    }
}

/// <summary>A change of the voltage a probe reads: when, from which level to which, and the shape of the edge that gets there.</summary>
/// <param name="Time">The simulated time the source started to move, in nanoseconds.</param>
/// <param name="FromVolts">The settled voltage before; the same as <paramref name="ToVolts"/> when nothing moves and the probe is only to be read again.</param>
/// <param name="ToVolts">The settled voltage after.</param>
/// <param name="Shape">What the edge looks like where the probe's tip is.</param>
public readonly record struct SignalEdge(long Time, double FromVolts, double ToVolts, EdgeShape Shape);
