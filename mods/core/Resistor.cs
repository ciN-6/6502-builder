using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// A 1 kΩ resistor, <c>core.resistor-1k</c>: two leads planted from one hole to another, at most six holes apart. It
/// has no chip: it joins its two nets without merging them, and on a net no strong driver holds it brings the level
/// of the other side, weak (<see cref="NetLinks"/>), as a pull-up on RESB brings a 1 that a button to ground beats.
/// </summary>
public static class Resistor
{
    /// <summary>How far apart, in holes, its leads reach at most.</summary>
    public const int MaxSpan = 6;

    /// <summary>Its resistance, in ohms.</summary>
    public const double Ohms = 1000;

    /// <summary>The most power any resistor of <c>core</c> stands, in watts: a quarter-watt one.</summary>
    public const double MaxWatts = 0.25;

    /// <summary>The data of the part, as its data file <c>parts/resistor-1k.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.resistor-1k",
        "core.part.resistor-1k",
        [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive)],
        new TwoLeadPackage(MaxSpan),
        new Money(10),
        drawing: new ResistorDrawing(Ohms),
        resistors: [new ResistorData(1, 2, Ohms) { MaxWatts = Resistor.MaxWatts }]);
}

/// <summary>
/// A 220 Ω resistor, <c>core.resistor-220</c>: the 1 kΩ's twin (<see cref="Resistor"/>) with another value, in series
/// with each LED of port B.
/// </summary>
public static class Resistor220
{
    /// <summary>Its resistance, in ohms.</summary>
    public const double Ohms = 220;

    /// <summary>The data of the part, as its data file <c>parts/resistor-220.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.resistor-220",
        "core.part.resistor-220",
        [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive)],
        new TwoLeadPackage(Resistor.MaxSpan),
        new Money(10),
        drawing: new ResistorDrawing(Ohms),
        resistors: [new ResistorData(1, 2, Ohms) { MaxWatts = Resistor.MaxWatts }]);
}

/// <summary>
/// A 15 Ω resistor, <c>core.resistor-15</c>: the 1 kΩ's twin (<see cref="Resistor"/>) with another value, in series with the
/// backlight of the 8×2 LCD. The only one 5 V can burn out: between the two rails it takes 333 mA, and stands 129.
/// </summary>
public static class Resistor15
{
    /// <summary>Its resistance, in ohms.</summary>
    public const double Ohms = 15;

    /// <summary>The data of the part, as its data file <c>parts/resistor-15.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.resistor-15",
        "core.part.resistor-15",
        [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive)],
        new TwoLeadPackage(Resistor.MaxSpan),
        new Money(10),
        drawing: new ResistorDrawing(Ohms),
        resistors: [new ResistorData(1, 2, Ohms) { MaxWatts = Resistor.MaxWatts }]);
}

/// <summary>
/// What a resistor draws over its body: its colour bands, read from its leads' end: two digits, a multiplier and a
/// gold band for 5 %. The body is the one the package draws, along the middle of the leads, turned as they are.
/// </summary>
public sealed class ResistorDrawing : IPartDrawing
{
    /// <summary>The colours of the digits 0 to 9: black, brown, red, orange, yellow, green, blue, violet, grey, white.</summary>
    public static readonly IReadOnlyList<PaintColor> DigitColours =
    [
        new(0x1C, 0x1C, 0x1C), new(0x7A, 0x44, 0x1E), new(0xD0, 0x24, 0x24), new(0xF0, 0x80, 0x20), new(0xF2, 0xD0, 0x20),
        new(0x2C, 0xA0, 0x40), new(0x2C, 0x5C, 0xD8), new(0x8C, 0x3C, 0xC0), new(0x80, 0x80, 0x80), new(0xF4, 0xF4, 0xF4),
    ];

    /// <summary>The tolerance band: gold, 5 %.</summary>
    public static readonly PaintColor Gold = new(0xC8, 0xA0, 0x40);

    /// <param name="ohms">The resistance its bands show, at least 10 Ω.</param>
    public ResistorDrawing(double ohms)
    {
        Bands = BandsOf(ohms);
    }

    /// <summary>Its four bands, from the first lead: two digits, the multiplier, the tolerance.</summary>
    public IReadOnlyList<PaintColor> Bands { get; }

    /// <summary>The bands of a resistance, rounded to two significant digits.</summary>
    public static IReadOnlyList<PaintColor> BandsOf(double ohms)
    {
        if (!(ohms >= 10))
            throw new ArgumentOutOfRangeException(nameof(ohms), ohms, "Four bands show 10 Ω or more.");

        var exponent = (int)Math.Floor(Math.Log10(ohms)) - 1;
        var digits = (int)Math.Round(ohms / Math.Pow(10, exponent));
        if (digits == 100)
            (digits, exponent) = (10, exponent + 1);
        return [DigitColours[digits / 10], DigitColours[digits % 10], DigitColours[Math.Min(exponent, 9)], Gold];
    }

    public void Draw(IPainter painter)
    {
        if (painter.Pins.Count != 2)
            return;

        var (first, second) = (painter.Pins[0], painter.Pins[1]);
        var length = Math.Sqrt((second.X - first.X) * (second.X - first.X) + (second.Y - first.Y) * (second.Y - first.Y));
        if (length == 0)
            return;

        // The same body as the package's: half its length along the leads, at most 130, and 45 to each side.
        var (ux, uy) = ((second.X - first.X) / length, (second.Y - first.Y) / length);
        var half = Math.Min(130, length * 0.32);
        const double width = 43;
        var centre = new PaintPoint((first.X + second.X) / 2, (first.Y + second.Y) / 2);
        PaintPoint At(double along, double across) => new(centre.X + ux * along - uy * across, centre.Y + uy * along + ux * across);

        double[] places = [-0.62, -0.32, -0.02, 0.6];
        var band = half * 0.16;
        for (var b = 0; b < Bands.Count; b++)
        {
            var middle = places[b] * half;
            var quad = new PaintPathBuilder(At(middle - band / 2, -width))
                .LineTo(At(middle + band / 2, -width))
                .LineTo(At(middle + band / 2, width))
                .LineTo(At(middle - band / 2, width))
                .Close()
                .Build();
            painter.Path(quad, Bands[b]);
        }
    }
}
