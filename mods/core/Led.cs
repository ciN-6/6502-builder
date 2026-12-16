using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// A red LED, <c>core.led</c>: two leads planted from one hole to another, the anode in the first, at most four holes
/// apart. It joins its two nets without merging them and drives neither. In the first milestone it is lit while its
/// anode is at 1 and its cathode at 0, whatever their strength; the current through it, its heat and burning it out come
/// with the analog nets. Its visual channel, <c>brightness</c>, is the fraction of time it is lit. It is an interface
/// part: a judge reads whether it is lit from its two pins (<see cref="IsLit"/>).
/// </summary>
public static class Led
{
    /// <summary>Its pins: the anode, then the cathode.</summary>
    public const int Anode = 1, Cathode = 2;

    /// <summary>How far apart, in holes, its leads reach at most.</summary>
    public const int MaxSpan = 4;

    /// <summary>The index of its one visual channel, its brightness.</summary>
    public const int Brightness = 0;

    /// <summary>The data of the part, as its data file <c>parts/led.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.led",
        "core.part.led",
        [new(Anode, "A", PinKind.Passive), new(Cathode, "K", PinKind.Passive)],
        new TwoLeadPackage(MaxSpan),
        new Money(20),
        visualChannels: [new VisualChannelData("brightness")],
        drawing: new LedDrawing());

    /// <summary>Whether an LED is lit with these levels on its anode and cathode: the anode at 1, the cathode at 0.</summary>
    public static bool IsLit(NetValue anode, NetValue cathode) => anode.IsHigh() && cathode.IsLow();
}

/// <summary>The LED's chip: it drives nothing, and shows 1 while it is lit, 0 while it is not.</summary>
public sealed class LedChip : IChip
{
    public void OnInputsChanged(IChipContext context) =>
        context.SetVisual(Led.Brightness, Led.IsLit(context.Read(Led.Anode), context.Read(Led.Cathode)) ? 1 : 0);

    public void OnScheduledEvent(IChipContext context, int eventId) { }
}

/// <summary>
/// The LED seen from above: a red dome across its leads, flat on the cathode's side; and, in the layer of the electrical
/// state, its glow, as bright as it was lit since the frame before.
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

        painter.Ellipse(centre, Radius * 2.4, Radius * 2.4, Glow.WithAlpha((byte)(0x40 * brightness)));
        painter.Ellipse(centre, Radius * 1.5, Radius * 1.5, Glow.WithAlpha((byte)(0x70 * brightness)));
        painter.Ellipse(centre, Radius, Radius, Glow.WithAlpha((byte)(0xFF * brightness)));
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
