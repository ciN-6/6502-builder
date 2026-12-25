using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// A 0.1 µF ceramic capacitor, <c>core.capacitor-100n</c>: two leads planted from one hole to another, at most six holes
/// apart, either way round. It decouples (<see cref="DecouplingData"/>): between plus and minus, within 5 cm of a chip, it
/// keeps the chip's ground from jumping far enough for a false pulse (<see cref="GroundBounce"/>). It has no chip and
/// lets no current through.
/// </summary>
public static class Capacitor
{
    /// <summary>How far apart, in holes, its leads reach at most.</summary>
    public const int MaxSpan = Resistor.MaxSpan;

    /// <summary>How far from a chip it still protects it, in thousandths of an inch: 20 holes, 5 cm.</summary>
    public const int ReachMils = 2000;

    /// <summary>The data of the part, as its data file <c>parts/capacitor-100n.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.capacitor-100n",
        "core.part.capacitor-100n",
        [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive)],
        new TwoLeadPackage(MaxSpan),
        new Money(10),
        drawing: new CapacitorDrawing(),
        decoupling: new DecouplingData(1, 2, ReachMils));
}

/// <summary>What a <see cref="Capacitor"/> draws over its package: a ceramic disc across its leads, marked with its value.</summary>
public sealed class CapacitorDrawing : IPartDrawing
{
    /// <summary>The marking of 0.1 µF: 10 followed by four zeros, in picofarads.</summary>
    public const string Marking = "104";

    /// <summary>The disc's radius, in thousandths of an inch.</summary>
    public const double Radius = 95;

    private static readonly PaintColor Ceramic = new(0xD8, 0x8A, 0x28);
    private static readonly PaintColor Edge = new(0x8A, 0x52, 0x10);
    private static readonly PaintColor Ink = new(0x30, 0x1C, 0x08);

    public void Draw(IPainter painter)
    {
        if (painter.Pins.Count != 2)
            return;

        var (first, second) = (painter.Pins[0], painter.Pins[1]);
        var centre = new PaintPoint((first.X + second.X) / 2, (first.Y + second.Y) / 2);
        painter.Ellipse(centre, Radius, Radius, Ceramic, new PaintStroke(Edge, 12));
        painter.Text(PaintText.Raw(Marking), centre, 80, Ink, TextAlignment.Centre);
    }
}
