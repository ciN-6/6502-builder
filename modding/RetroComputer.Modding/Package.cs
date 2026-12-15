namespace RetroComputer.Modding;

/// <summary>The package of a part: how its pins sit, which says where it fits on a breadboard.</summary>
public abstract record Package
{
    /// <summary>The distance between two neighbouring pins, in thousandths of an inch: 0.1 in.</summary>
    public const int PinPitchMils = 100;

    private protected Package() { }

    /// <summary>How many pins the package has.</summary>
    public abstract int PinCount { get; }
}

/// <summary>
/// A dual in-line package: two rows of pins at the pin pitch, pin 1 at one end of the first row and the
/// numbering going on down the other row the other way.
/// </summary>
public sealed record DipPackage : Package
{
    /// <param name="pinCount">An even number of pins, at least 2.</param>
    /// <param name="width">The distance between the rows.</param>
    /// <exception cref="ArgumentOutOfRangeException">The pin count is not even or less than 2.</exception>
    public DipPackage(int pinCount, DipWidth width)
    {
        if (pinCount < 2 || pinCount % 2 != 0)
            throw new ArgumentOutOfRangeException(nameof(pinCount), pinCount, "A DIP has an even number of pins, at least 2.");

        PinCount = pinCount;
        Width = width;
    }

    /// <inheritdoc/>
    public override int PinCount { get; }

    /// <summary>The distance between the rows.</summary>
    public DipWidth Width { get; }
}

/// <summary>The distance between the two rows of a DIP.</summary>
public enum DipWidth
{
    /// <summary>Rows 0.3 in apart, as on a 74HC00.</summary>
    Narrow,

    /// <summary>Rows 0.6 in apart, as on a W65C02S.</summary>
    Wide,
}

/// <summary>The geometry of DIP widths.</summary>
public static class DipWidthExtensions
{
    /// <summary>The distance between the rows, in thousandths of an inch.</summary>
    public static int RowSpacingMils(this DipWidth width) => width switch
    {
        DipWidth.Narrow => 300,
        DipWidth.Wide => 600,
        _ => throw new ArgumentOutOfRangeException(nameof(width), width, null),
    };
}

/// <summary>An off-board module reached through a connector of pins at the pin pitch, such as an instrument.</summary>
public sealed record ModulePackage : Package
{
    /// <param name="pinCount">How many pins the connector has, at least 1.</param>
    /// <exception cref="ArgumentOutOfRangeException">The pin count is less than 1.</exception>
    public ModulePackage(int pinCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pinCount);
        PinCount = pinCount;
    }

    /// <inheritdoc/>
    public override int PinCount { get; }
}

/// <summary>A part with no pins that holds other parts in its holes, such as a breadboard.</summary>
public sealed record BoardPackage : Package
{
    /// <inheritdoc/>
    public override int PinCount => 0;
}

/// <summary>
/// A part with two leads, such as a resistor or an LED, planted from one hole to another, its leads bent to reach
/// them as far apart as <see cref="MaxSpan"/> allows.
/// </summary>
public sealed record TwoLeadPackage : Package
{
    /// <param name="maxSpan">
    /// How far apart its leads may be planted, at most, in pin pitches; <see langword="null"/>, the default, for no
    /// limit.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">The span is less than 1.</exception>
    public TwoLeadPackage(int? maxSpan = null)
    {
        if (maxSpan is < 1)
            throw new ArgumentOutOfRangeException(nameof(maxSpan), maxSpan, "Leads reach at least one pin pitch apart.");
        MaxSpan = maxSpan;
    }

    /// <inheritdoc/>
    public override int PinCount => 2;

    /// <summary>How far apart its leads may be planted, at most, in pin pitches; <see langword="null"/> for no limit.</summary>
    public int? MaxSpan { get; }
}

/// <summary>A wire, such as a jumper: no pins of its own, two ends that plug into holes or onto pins.</summary>
public sealed record WirePackage : Package
{
    /// <inheritdoc/>
    public override int PinCount => 0;
}
