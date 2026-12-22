namespace RetroComputer.Modding;

/// <summary>
/// Pins of a part joined by metal inside it: whatever is wired to them is on one net. Without a control the contact
/// is always made, as between a push-button's paired legs; with one, it is made only while that switch or
/// push-button is on, as when the button is pressed. Operating the control joins or parts the nets at once, with no
/// change to the build: the chips keep their state.
/// </summary>
public sealed record ContactData
{
    /// <param name="pins">The pins it joins, at least two, each once.</param>
    /// <param name="controlId">The switch or push-button of the part that makes it; <see langword="null"/>, the default, for a contact always made.</param>
    /// <exception cref="ArgumentException">It joins fewer than two pins, or one twice.</exception>
    public ContactData(IReadOnlyList<int> pins, string? controlId = null)
    {
        ArgumentNullException.ThrowIfNull(pins);
        if (pins.Count < 2)
            throw new ArgumentException("A contact joins at least two pins.", nameof(pins));
        if (pins.Distinct().Count() != pins.Count)
            throw new ArgumentException("A contact joins each pin once.", nameof(pins));
        if (controlId is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(controlId);

        Pins = [.. pins];
        ControlId = controlId;
    }

    /// <summary>The pins it joins.</summary>
    public IReadOnlyList<int> Pins { get; }

    /// <summary>The switch or push-button that makes it, or <see langword="null"/> for a contact always made.</summary>
    public string? ControlId { get; }
}

/// <summary>
/// A resistor between two pins of a part. It joins their two nets without merging them: on a net no strong driver
/// holds, it brings the level of the other side, weak (<see cref="NetLinks"/>), as a pull-up brings a 1.
/// </summary>
public sealed record ResistorData
{
    private readonly double? _maxWatts;

    /// <param name="firstPin">One of its ends.</param>
    /// <param name="secondPin">The other, a different pin.</param>
    /// <param name="ohms">Its resistance, in ohms, more than 0.</param>
    /// <exception cref="ArgumentException">Both ends are the same pin.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The resistance is not more than 0.</exception>
    public ResistorData(int firstPin, int secondPin, double ohms)
    {
        if (firstPin == secondPin)
            throw new ArgumentException($"A resistor joins two different pins, not pin {firstPin} to itself.", nameof(secondPin));
        if (!(ohms > 0) || double.IsInfinity(ohms))
            throw new ArgumentOutOfRangeException(nameof(ohms), ohms, "A resistance is more than 0 ohms and finite.");

        FirstPin = firstPin;
        SecondPin = secondPin;
        Ohms = ohms;
    }

    /// <summary>One of its ends.</summary>
    public int FirstPin { get; }

    /// <summary>The other end.</summary>
    public int SecondPin { get; }

    /// <summary>Its resistance, in ohms.</summary>
    public double Ohms { get; }

    /// <summary>
    /// The most power it stands, in watts, such as 0.25 for a quarter-watt one; <see langword="null"/>, the default, for one
    /// that never burns out.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">It is not more than 0, or not finite.</exception>
    public double? MaxWatts
    {
        get => _maxWatts;
        init => _maxWatts = value is { } watts ? ElementOverload.CheckLimit(watts, nameof(MaxWatts)) : null;
    }

    /// <summary>The current that gives <see cref="MaxWatts"/> through it, in amperes; <see langword="null"/> with no limit.</summary>
    public double? MaxAmperes => MaxWatts is { } watts ? Math.Sqrt(watts / Ohms) : null;
}
