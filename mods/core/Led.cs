using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// A red LED, <c>core.led</c>: two leads planted from one hole to another, the anode in the first, at most four holes
/// apart. It is an analog element: a one-way element with a threshold of 2 V and 10 Ω inside, so the current it lets
/// through is what the nets around it leave (<see cref="IChipContext.Current"/>). It is lit from
/// <see cref="LitAmperes"/> up, on the screen as for a judge (<see cref="IsLit"/>); its visual channel,
/// <c>brightness</c>, follows the current (<see cref="BrightnessAt"/>) averaged over the snapshot's window. It is an
/// interface part: a judge reads whether it is lit from its element's current.
/// </summary>
public static class Led
{
    /// <summary>Its pins: the anode, then the cathode.</summary>
    public const int Anode = 1, Cathode = 2;

    /// <summary>How far apart, in holes, its leads reach at most.</summary>
    public const int MaxSpan = 4;

    /// <summary>The index of its one visual channel, its brightness.</summary>
    public const int Brightness = 0;

    /// <summary>The index of its one analog element, in <see cref="PartData.AnalogElements"/>.</summary>
    public const int Element = 0;

    /// <summary>The voltage from anode to cathode below which nothing goes through.</summary>
    public const double ThresholdVolts = 2;

    /// <summary>Its internal resistance, in ohms.</summary>
    public const double InternalOhms = 10;

    /// <summary>The most current it stands, in amperes: 30 mA, the continuous current of a Kingbright WP7113ID.</summary>
    public const double MaxAmperes = 0.030;

    /// <summary>It is lit from this current up, in amperes: 1 mA.</summary>
    public const double LitAmperes = 0.001;

    /// <summary>The current at which it shines fully, in amperes: 10 mA.</summary>
    public const double FullAmperes = 0.010;

    /// <summary>The data of the part, as its data file <c>parts/led.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.led",
        "core.part.led",
        [new(Anode, "A", PinKind.Passive), new(Cathode, "K", PinKind.Passive)],
        new TwoLeadPackage(MaxSpan),
        new Money(20),
        visualChannels: [new VisualChannelData("brightness")],
        drawing: new LedDrawing(),
        analogElements: [new OneWayElementData(Anode, Cathode, ThresholdVolts, InternalOhms) { MaxAmperes = MaxAmperes }]);

    /// <summary>Whether an LED with this current through it, in amperes, is lit: from 1 mA up.</summary>
    public static bool IsLit(double amperes) => amperes >= LitAmperes;

    /// <summary>
    /// How bright an LED is with this current through it, in amperes: 0 under 1 mA, then in proportion up to 1 at
    /// 10 mA.
    /// </summary>
    public static double BrightnessAt(double amperes) => IsLit(amperes) ? Math.Min(1, amperes / FullAmperes) : 0;
}

/// <summary>The LED's chip: it drives nothing, and shows a brightness that follows its current.</summary>
public sealed class LedChip : IChip
{
    public void OnInputsChanged(IChipContext context) =>
        context.SetVisual(Led.Brightness, Led.BrightnessAt(context.Current(Led.Element)));

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}

/// <summary>
/// The LED seen from above: a red dome across its leads, flat on the cathode's side; and, in the layer of the electrical
/// state, its glow, as bright as it was lit since the frame before, and brighter and wider still the closer to burning out
/// it is (<see cref="IPainter.Overloads"/>).
/// </summary>
public sealed class LedDrawing : IPartDrawing
{
    /// <summary>The dome's colour, unlit.</summary>
    public static readonly PaintColor Dome = new(0x8A, 0x14, 0x14);

    /// <summary>The colour it glows, lit.</summary>
    public static readonly PaintColor Glow = new(0xFF, 0x3C, 0x28);

    /// <summary>The dome's radius, in thousandths of an inch: a 5 mm LED.</summary>
    public const double Radius = 100;

    public void Draw(IPainter painter)
    {
        if (Frame(painter) is not var (centre, ux, uy))
            return;

        painter.Ellipse(centre, Radius, Radius, Dome, new PaintStroke(new PaintColor(0x52, 0x0A, 0x0A), 10));
        // The flat on the cathode's side, across the dome.
        var flat = Radius * 0.78;
        var across = Math.Sqrt(Radius * Radius - flat * flat);
        painter.Line(
            new PaintPoint(centre.X + ux * flat - uy * across, centre.Y + uy * flat + ux * across),
            new PaintPoint(centre.X + ux * flat + uy * across, centre.Y + uy * flat - ux * across),
            new PaintStroke(new PaintColor(0x52, 0x0A, 0x0A), 14));
        painter.Ellipse(new PaintPoint(centre.X - Radius * 0.35, centre.Y - Radius * 0.35), Radius * 0.22, Radius * 0.22, new PaintColor(0xFF, 0xFF, 0xFF, 0x50));
    }

    public void DrawVisuals(IPainter painter)
    {
        if (painter.Visuals.Count <= Led.Brightness || Frame(painter) is not var (centre, _, _))
            return;
        var brightness = Math.Clamp(painter.Visuals[Led.Brightness], 0, 1);
        if (brightness < 0.01)
            return;

        // Past its limit it shines too bright, more and more: its halo spreads and its core goes from red toward white.
        var overload = painter.Overloads.Count > Led.Element ? Math.Clamp(painter.Overloads[Led.Element], 0, 1) : 0;
        var spread = 1 + 1.2 * overload;
        var heat = new PaintColor(
            Glow.R, (byte)(Glow.G + (0xF0 - Glow.G) * overload), (byte)(Glow.B + (0xE0 - Glow.B) * overload));
        painter.Ellipse(centre, Radius * 2.4 * spread, Radius * 2.4 * spread, Glow.WithAlpha((byte)(0x40 * brightness)));
        painter.Ellipse(centre, Radius * 1.5 * spread, Radius * 1.5 * spread, Glow.WithAlpha((byte)(0x70 * brightness)));
        painter.Ellipse(centre, Radius, Radius, heat.WithAlpha((byte)(0xFF * brightness)));
        painter.Ellipse(centre, Radius * 0.45, Radius * 0.45, new PaintColor(0xFF, 0xD8, 0xC8, (byte)(0xE0 * brightness)));
    }

    /// <summary>The middle of the leads, and the unit vector from the anode to the cathode; none for leads in one point.</summary>
    private static (PaintPoint Centre, double Ux, double Uy)? Frame(IPainter painter)
    {
        if (painter.Pins.Count != 2)
            return null;
        var (anode, cathode) = (painter.Pins[0], painter.Pins[1]);
        var length = Math.Sqrt((cathode.X - anode.X) * (cathode.X - anode.X) + (cathode.Y - anode.Y) * (cathode.Y - anode.Y));
        if (length == 0)
            return null;
        return (new PaintPoint((anode.X + cathode.X) / 2, (anode.Y + cathode.Y) / 2), (cathode.X - anode.X) / length, (cathode.Y - anode.Y) / length);
    }
}
