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

    /// <summary>
    /// The pins that have a leg, in order, for a package that lacks some, such as an oscillator's metal can with only the
    /// four corner legs of a DIP-14; <see langword="null"/>, the default, when every pin has one. A pin without a leg keeps
    /// its number and is <see cref="PinKind.NotConnected"/>: nothing draws it, no hole takes it and no wire plugs onto it.
    /// Pin 1, the part's origin, always has one.
    /// </summary>
    /// <exception cref="ArgumentException">The list lacks pin 1, names a pin the package does not have, or names one twice.</exception>
    public IReadOnlyList<int>? Legs
    {
        get => _legs;
        init
        {
            if (value is null) return;
            if (!value.Contains(1) || value.Any(pin => pin < 1 || pin > PinCount) || value.Distinct().Count() != value.Count)
                throw new ArgumentException($"The legs of a DIP are some of its pins, 1 to {PinCount}, each once, pin 1 among them.", nameof(Legs));
            _legs = value.Count == PinCount ? null : [.. value.Order()];
        }
    }

    private readonly int[]? _legs;

    /// <summary>Whether a pin, by its number from 1, has a leg. Allocates nothing.</summary>
    public bool HasLeg(int pin) => _legs is null || Array.IndexOf(_legs, pin) >= 0;

    /// <inheritdoc/>
    public bool Equals(DipPackage? other) =>
        other is not null && PinCount == other.PinCount && Width == other.Width && (_legs ?? []).AsSpan().SequenceEqual(other._legs ?? []);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(PinCount, Width, _legs?.Length ?? 0);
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

/// <summary>
/// A part whose pins stand at places its data gives, all on the pin pitch, such as a trimmer potentiometer's three pins
/// with the wiper one row off the other two. It is planted on a breadboard like a DIP, every pin in a hole of its own
/// piece of metal.
/// </summary>
public sealed record PinPatternPackage : Package
{
    /// <param name="offsets">
    /// Where each pin stands from pin 1, in thousandths of an inch, pin <c>n</c> at index <c>n − 1</c>; the first is (0, 0),
    /// each a multiple of the pin pitch, no two the same.
    /// </param>
    /// <param name="body">The rectangle its body covers, in thousandths of an inch from pin 1.</param>
    /// <exception cref="ArgumentException">There are fewer than one pin, the first is not at the origin, one is off the pitch or two coincide.</exception>
    public PinPatternPackage(IReadOnlyList<PaintPoint> offsets, PaintRectangle body)
    {
        ArgumentNullException.ThrowIfNull(offsets);
        if (offsets.Count < 1)
            throw new ArgumentException("A pin pattern has at least one pin.", nameof(offsets));
        if (offsets[0] != new PaintPoint(0, 0))
            throw new ArgumentException("The first pin of a pattern is at (0, 0).", nameof(offsets));
        foreach (var offset in offsets)
        {
            if (offset.X % PinPitchMils != 0 || offset.Y % PinPitchMils != 0)
                throw new ArgumentException($"A pin at {offset} is off the {PinPitchMils}-mil pitch.", nameof(offsets));
        }
        if (offsets.Distinct().Count() != offsets.Count)
            throw new ArgumentException("Two pins of a pattern stand at the same place.", nameof(offsets));

        Offsets = [.. offsets];
        Body = body;
    }

    /// <inheritdoc/>
    public override int PinCount => Offsets.Count;

    /// <summary>Where each pin stands from pin 1, in thousandths of an inch.</summary>
    public IReadOnlyList<PaintPoint> Offsets { get; }

    /// <summary>The rectangle its body covers, in thousandths of an inch from pin 1.</summary>
    public PaintRectangle Body { get; }

    /// <inheritdoc/>
    public bool Equals(PinPatternPackage? other) => other is not null && Offsets.SequenceEqual(other.Offsets) && Body == other.Body;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Offsets.Count, Offsets[^1]);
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

/// <summary>
/// A wire, such as a jumper, or a cable: no pins of its own, two ends that plug into holes or onto pins. A wire is a
/// cable of one conductor (ADR-0012): conductor <c>i</c> joins plug <c>i</c> of one end to plug <c>i</c> of the other,
/// each in its own net.
/// </summary>
public sealed record WirePackage : Package
{
    /// <param name="conductors">How many conductors it has, at least 1; 1, the default, for a wire.</param>
    /// <exception cref="ArgumentOutOfRangeException">There are fewer than one conductor.</exception>
    public WirePackage(int conductors = 1)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(conductors, 1);
        Conductors = conductors;
    }

    /// <inheritdoc/>
    public override int PinCount => 0;

    /// <summary>How many conductors run side by side between the two ends, which are each a row of as many plugs.</summary>
    public int Conductors { get; }
}

/// <summary>
/// The board of an off-board instrument, such as an Arduino: a rectangle lying on the workbench with its pins in
/// headers wherever the board has them. It never plugs into holes: wires plug onto its pins. Its origin, from which
/// its headers are placed, is the board's top left corner.
/// </summary>
public sealed record HeaderPackage : Package
{
    private readonly PaintPoint[] _pinOffsets;

    /// <param name="widthMils">How wide the board is, in thousandths of an inch, more than 0.</param>
    /// <param name="heightMils">How high the board is, in thousandths of an inch, more than 0.</param>
    /// <param name="headers">Its headers, which hold each pin of the part once, numbered from 1 with no gap.</param>
    /// <exception cref="ArgumentOutOfRangeException">The board has no width or no height.</exception>
    /// <exception cref="ArgumentException">A pin is in no header, in two, or past the others' numbers.</exception>
    public HeaderPackage(int widthMils, int heightMils, IReadOnlyList<PinHeader> headers)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthMils);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(heightMils);
        ArgumentNullException.ThrowIfNull(headers);

        var count = 0;
        foreach (var header in headers)
            count += header.Pins.Count;
        var offsets = new PaintPoint?[count];
        foreach (var header in headers)
        {
            for (var i = 0; i < header.Pins.Count; i++)
            {
                var pin = header.Pins[i];
                if (pin < 1 || pin > count)
                    throw new ArgumentException($"A header names the pin {pin}; the board's {count} pins are numbered from 1.", nameof(headers));
                if (offsets[pin - 1] is not null)
                    throw new ArgumentException($"The pin {pin} is in two headers.", nameof(headers));
                offsets[pin - 1] = header.PinAt(i);
            }
        }

        WidthMils = widthMils;
        HeightMils = heightMils;
        Headers = [.. headers];
        _pinOffsets = [.. offsets.Select(offset => offset!.Value)];
    }

    /// <inheritdoc/>
    public override int PinCount => _pinOffsets.Length;

    /// <summary>How wide the board is, in thousandths of an inch.</summary>
    public int WidthMils { get; }

    /// <summary>How high the board is, in thousandths of an inch.</summary>
    public int HeightMils { get; }

    /// <summary>Its headers, in the order the data gives them.</summary>
    public IReadOnlyList<PinHeader> Headers { get; }

    /// <summary>Where a pin is, by its number from 1, from the board's top left corner.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The board has no such pin.</exception>
    public PaintPoint PinOffset(int pin)
    {
        if (pin < 1 || pin > _pinOffsets.Length)
            throw new ArgumentOutOfRangeException(nameof(pin), pin, $"The board has pins 1 to {_pinOffsets.Length}.");
        return _pinOffsets[pin - 1];
    }

    /// <inheritdoc/>
    public bool Equals(HeaderPackage? other) =>
        other is not null && WidthMils == other.WidthMils && HeightMils == other.HeightMils && Headers.SequenceEqual(other.Headers);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(WidthMils, HeightMils, Headers.Count);
}

/// <summary>
/// A row of a board's pins at the pin pitch, such as an Arduino's header: its first pin at (<paramref name="XMils"/>,
/// <paramref name="YMils"/>) from the board's top left corner, the next ones across to the right or down.
/// </summary>
/// <param name="XMils">Where its first pin is, across, in thousandths of an inch.</param>
/// <param name="YMils">Where its first pin is, down, in thousandths of an inch.</param>
/// <param name="Direction">Which way it runs from its first pin.</param>
/// <param name="Pins">The numbers of its pins, in order from the first; at least one.</param>
/// <exception cref="ArgumentException">It holds no pin.</exception>
public sealed record PinHeader(int XMils, int YMils, HeaderDirection Direction, IReadOnlyList<int> Pins)
{
    /// <summary>The numbers of its pins, in order from the first.</summary>
    public IReadOnlyList<int> Pins { get; } = Pins is { Count: > 0 } ? [.. Pins] : throw new ArgumentException("A header holds at least one pin.", nameof(Pins));

    /// <summary>Where its pin at an index is, from the board's top left corner.</summary>
    public PaintPoint PinAt(int index) => Direction == HeaderDirection.Down
        ? new PaintPoint(XMils, YMils + index * PinPitchMils)
        : new PaintPoint(XMils + index * PinPitchMils, YMils);

    private const int PinPitchMils = Package.PinPitchMils;

    /// <inheritdoc/>
    public bool Equals(PinHeader? other) =>
        other is not null && (XMils, YMils, Direction) == (other.XMils, other.YMils, other.Direction) && Pins.SequenceEqual(other.Pins);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(XMils, YMils, Direction, Pins.Count);
}

/// <summary>Which way a <see cref="PinHeader"/> runs from its first pin.</summary>
public enum HeaderDirection
{
    /// <summary>To the right.</summary>
    Across,

    /// <summary>Downwards.</summary>
    Down,
}
