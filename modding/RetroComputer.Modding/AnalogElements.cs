namespace RetroComputer.Modding;

/// <summary>
/// An analog element of a part: what makes the nets of its pins analog (<see cref="AnalogNets"/>). Declared in the
/// part's data, with no code; its index in <see cref="PartData.AnalogElements"/> names it in
/// <see cref="IChipContext.Current"/> and <see cref="IChipContext.SetElement"/>.
/// </summary>
public abstract record AnalogElementData
{
    private protected AnalogElementData()
    {
    }

    private readonly double? _maxAmperes;

    /// <summary>The pins it touches.</summary>
    public abstract IReadOnlyList<int> Pins { get; }

    /// <summary>
    /// The key of its translated name, such as a backlight's; <see langword="null"/>, the default, when the part's name says
    /// enough. The name is whole, as it begins the announcement of its burn-out ("<em>8×2 LCD backlight</em> burnt out: too
    /// much current"): it says which part it belongs to.
    /// </summary>
    public string? NameKey { get; init; }

    /// <summary>
    /// The most current it stands, in amperes, either way: above it an overload builds up until it burns out
    /// (<see cref="ElementOverload"/>). <see langword="null"/>, the default, for one that never burns out.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">It is not more than 0, or not finite.</exception>
    public double? MaxAmperes
    {
        get => _maxAmperes;
        init => _maxAmperes = value is { } amperes ? ElementOverload.CheckLimit(amperes, nameof(MaxAmperes)) : null;
    }
}

/// <summary>
/// What a part puts on one of its pins, seen from the net: a voltage behind a conductance, such as an input's resistor
/// ladder. The part's chip may change both while it runs (<see cref="IChipContext.SetElement"/>); they come back to
/// what is declared here when it is switched on or off.
/// </summary>
public sealed record SourceElementData : AnalogElementData
{
    /// <param name="pin">The pin.</param>
    /// <param name="siemens">Its conductance, in siemens (1 ÷ ohms), 0 or more; 0 for a pin that lets nothing through.</param>
    /// <param name="volts">Its equivalent voltage: the pin's, with nothing else on its net.</param>
    /// <exception cref="ArgumentOutOfRangeException">The conductance is negative, or one of them is not finite.</exception>
    public SourceElementData(int pin, double siemens, double volts)
    {
        Check(siemens, volts);
        Pin = pin;
        Siemens = siemens;
        Volts = volts;
        Pins = [pin];
    }

    /// <summary>The pin.</summary>
    public int Pin { get; }

    /// <summary>Its conductance, in siemens, until the chip changes it.</summary>
    public double Siemens { get; }

    /// <summary>Its equivalent voltage, until the chip changes it.</summary>
    public double Volts { get; }

    /// <inheritdoc/>
    public override IReadOnlyList<int> Pins { get; }

    /// <summary>Refuses a conductance or a voltage no element can have.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The conductance is negative, or one of them is not finite.</exception>
    public static void Check(double siemens, double volts)
    {
        if (!(siemens >= 0) || !double.IsFinite(siemens))
            throw new ArgumentOutOfRangeException(nameof(siemens), siemens, "A conductance is 0 siemens or more, and finite.");
        if (!double.IsFinite(volts))
            throw new ArgumentOutOfRangeException(nameof(volts), volts, "A voltage is finite.");
    }
}

/// <summary>
/// An element current crosses one way only, from its anode to its cathode, and only above a threshold: an LED, a
/// backlight. Above it, the current is what is left of the voltage over its internal resistance.
/// </summary>
public sealed record OneWayElementData : AnalogElementData
{
    /// <summary>Below this many amperes, what the calculation leaves is no current.</summary>
    private const double NoCurrent = 1e-9;

    /// <param name="anode">The pin current comes in by.</param>
    /// <param name="cathode">The pin it goes out by, a different one.</param>
    /// <param name="thresholdVolts">The voltage from anode to cathode below which nothing goes through, 0 or more.</param>
    /// <param name="ohms">Its internal resistance, in ohms, more than 0.</param>
    /// <exception cref="ArgumentException">Both ends are the same pin.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The threshold is negative, the resistance not more than 0, or one of them not finite.</exception>
    public OneWayElementData(int anode, int cathode, double thresholdVolts, double ohms)
    {
        if (anode == cathode)
            throw new ArgumentException($"A one-way element joins two different pins, not pin {anode} to itself.", nameof(cathode));
        if (!(thresholdVolts >= 0) || !double.IsFinite(thresholdVolts))
            throw new ArgumentOutOfRangeException(nameof(thresholdVolts), thresholdVolts, "A threshold is 0 volts or more, and finite.");
        if (!(ohms > 0) || !double.IsFinite(ohms))
            throw new ArgumentOutOfRangeException(nameof(ohms), ohms, "A resistance is more than 0 ohms and finite.");

        Anode = anode;
        Cathode = cathode;
        ThresholdVolts = thresholdVolts;
        Ohms = ohms;
        Pins = [anode, cathode];
    }

    /// <summary>The pin current comes in by.</summary>
    public int Anode { get; }

    /// <summary>The pin current goes out by.</summary>
    public int Cathode { get; }

    /// <summary>The voltage from anode to cathode below which nothing goes through.</summary>
    public double ThresholdVolts { get; }

    /// <summary>Its internal resistance, in ohms.</summary>
    public double Ohms { get; }

    /// <inheritdoc/>
    public override IReadOnlyList<int> Pins { get; }

    /// <summary>The current through it, in amperes, with these voltages on its two pins; 0 the wrong way or under its threshold.</summary>
    public double CurrentAt(double anodeVolts, double cathodeVolts)
    {
        var amperes = (anodeVolts - cathodeVolts - ThresholdVolts) / Ohms;
        return amperes > NoCurrent ? amperes : 0;
    }
}

/// <summary>
/// A resistance between two pins that a knob sets (<see cref="ControlKind.Knob"/>): it goes in a straight line from
/// <see cref="OhmsAtFirstStop"/>, with the knob at its first position, to <see cref="OhmsAtLastStop"/> at its last. A
/// potentiometer is two of them sharing the wiper, one growing as the other shrinks. Turning the knob changes it with no
/// recompilation.
/// </summary>
public sealed record VariableResistorData : AnalogElementData
{
    /// <summary>The least a resistance goes down to, in ohms: a wiper at an end is still a conductor, not a short.</summary>
    public const double MinOhms = 0.001;

    /// <param name="firstPin">One end.</param>
    /// <param name="secondPin">The other, a different pin.</param>
    /// <param name="ohmsAtFirstStop">The resistance with the knob at its first position, 0 or more.</param>
    /// <param name="ohmsAtLastStop">The resistance with the knob at its last position, 0 or more.</param>
    /// <param name="controlId">The knob of the part that sets it.</param>
    /// <exception cref="ArgumentException">Both ends are the same pin.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A resistance is negative or not finite.</exception>
    public VariableResistorData(int firstPin, int secondPin, double ohmsAtFirstStop, double ohmsAtLastStop, string controlId)
    {
        if (firstPin == secondPin)
            throw new ArgumentException($"A resistor joins two different pins, not pin {firstPin} to itself.", nameof(secondPin));
        if (!(ohmsAtFirstStop >= 0) || !double.IsFinite(ohmsAtFirstStop))
            throw new ArgumentOutOfRangeException(nameof(ohmsAtFirstStop), ohmsAtFirstStop, "A resistance is 0 ohms or more, and finite.");
        if (!(ohmsAtLastStop >= 0) || !double.IsFinite(ohmsAtLastStop))
            throw new ArgumentOutOfRangeException(nameof(ohmsAtLastStop), ohmsAtLastStop, "A resistance is 0 ohms or more, and finite.");
        ArgumentException.ThrowIfNullOrWhiteSpace(controlId);

        FirstPin = firstPin;
        SecondPin = secondPin;
        OhmsAtFirstStop = ohmsAtFirstStop;
        OhmsAtLastStop = ohmsAtLastStop;
        ControlId = controlId;
        Pins = [firstPin, secondPin];
    }

    /// <summary>One end.</summary>
    public int FirstPin { get; }

    /// <summary>The other end.</summary>
    public int SecondPin { get; }

    /// <summary>The resistance with the knob at its first position.</summary>
    public double OhmsAtFirstStop { get; }

    /// <summary>The resistance with the knob at its last position.</summary>
    public double OhmsAtLastStop { get; }

    /// <summary>The knob that sets it.</summary>
    public string ControlId { get; }

    /// <inheritdoc/>
    public override IReadOnlyList<int> Pins { get; }

    /// <summary>The resistance, in ohms, with the knob at a position out of a number of them; never under <see cref="MinOhms"/>.</summary>
    /// <param name="position">The knob's value, from 0.</param>
    /// <param name="positions">How many positions the knob has, at least 2.</param>
    public double OhmsAt(int position, int positions)
    {
        var share = (double)position / (positions - 1);
        return Math.Max(MinOhms, OhmsAtFirstStop + (OhmsAtLastStop - OhmsAtFirstStop) * share);
    }
}
