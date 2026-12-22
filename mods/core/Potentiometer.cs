using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// A 10 kΩ trimmer potentiometer, <c>core.potentiometer-10k</c>, after the Bourns 3386P-1-103T: a fixed resistance between
/// its two ends (pins 1 and 3) and a wiper (pin 2) that a knob slides from one end to the other. It has no chip: the
/// resistance from the wiper to each end is a variable resistor (<see cref="VariableResistorData"/>) that the knob's angle
/// sets, so the voltage of the wiper follows the angle between the voltages of its ends. It is planted on a breadboard by
/// its three pins, the wiper one row off the other two.
/// </summary>
public static class Potentiometer
{
    /// <summary>Its pins: one end, the wiper, the other end.</summary>
    public const int EndA = 1, Wiper = 2, EndB = 3;

    /// <summary>The knob, by index: the only control.</summary>
    public const int Angle = 0;

    /// <summary>The resistance between its ends, in ohms.</summary>
    public const double Ohms = 10_000;

    /// <summary>The angle of the knob, in whole degrees, from its first stop (0, the wiper on pin 1) to its last (280, on pin 3).</summary>
    public const int MaxAngle = 280;

    /// <summary>Where the knob is set when the part is placed: halfway.</summary>
    public const int InitialAngle = 140;

    /// <summary>The 9.53 mm (375 mils) square of its body, from pin 1: the pins stand on its lower edge, the wiper above them.</summary>
    public static readonly PaintRectangle BodyBounds = new(-87.5, -300, 375, 375);

    /// <summary>Where the knob lies, from pin 1: a disc in the middle of the body, the player turns it there.</summary>
    public static readonly PaintRectangle KnobBounds = new(-25, -237.5, 250, 250);

    /// <summary>The data of the part, as its data file <c>parts/potentiometer-10k.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.potentiometer-10k",
        "core.part.potentiometer-10k",
        [new(EndA, "1", PinKind.Passive), new(Wiper, "2", PinKind.Passive), new(EndB, "3", PinKind.Passive)],
        new PinPatternPackage([new PaintPoint(0, 0), new PaintPoint(100, -100), new PaintPoint(200, 0)], BodyBounds),
        new Money(250),
        controls: [new ControlData("angle", "core.part.potentiometer-10k.angle", ControlKind.Knob, bounds: KnobBounds, knobPositions: MaxAngle + 1, initialValue: InitialAngle)],
        drawing: new PotentiometerDrawing(),
        analogElements:
        [
            new VariableResistorData(EndA, Wiper, 0, Ohms, "angle"),
            new VariableResistorData(Wiper, EndB, Ohms, 0, "angle"),
        ]);
}

/// <summary>
/// What the <see cref="Potentiometer"/> draws over its package: the blue body, its brass knob with its slot, turned to the
/// angle it is set to, and the three pins' numbers.
/// </summary>
public sealed class PotentiometerDrawing : IPartDrawing
{
    private static readonly PaintColor Body = new(0x2A, 0x5C, 0xA8);
    private static readonly PaintColor BodyEdge = new(0x16, 0x34, 0x66);
    private static readonly PaintColor Knob = new(0xC9, 0xA2, 0x4A);
    private static readonly PaintColor KnobRim = new(0x7A, 0x5E, 0x1E);
    private static readonly PaintColor Slot = new(0x2E, 0x22, 0x08);
    private static readonly PaintColor Index = new(0xF4, 0xF0, 0xE0);

    /// <summary>
    /// How far the knob's slot points from straight up, in degrees clockwise, at an angle of the control: the knob turns
    /// through 280°, from 140° to the left of up at the first stop to 140° to the right at the last.
    /// </summary>
    public static double SlotDegrees(int angle) => angle - Potentiometer.InitialAngle;

    public void Draw(IPainter painter)
    {
        var angle = painter.Controls.Count > Potentiometer.Angle ? painter.Controls[Potentiometer.Angle] : Potentiometer.InitialAngle;
        painter.Rectangle(Potentiometer.BodyBounds, Body, new PaintStroke(BodyEdge, 10), cornerRadius: 14);

        var centre = Potentiometer.KnobBounds.Centre;
        var radius = Potentiometer.KnobBounds.Width / 2;
        painter.Ellipse(centre, radius, radius, Knob, new PaintStroke(KnobRim, 10));

        // The slot runs across the knob's whole width, its two ends where the knob points and the opposite.
        var radians = SlotDegrees(angle) * Math.PI / 180;
        var (dx, dy) = (Math.Sin(radians) * (radius - 18), -Math.Cos(radians) * (radius - 18));
        painter.Line(new PaintPoint(centre.X - dx, centre.Y - dy), new PaintPoint(centre.X + dx, centre.Y + dy), new PaintStroke(Slot, 26, RoundCaps: true));
        // A dot beside the end where the knob points, so that its angle reads without doubt.
        var (px, py) = (Math.Sin(radians) * (radius - 60), -Math.Cos(radians) * (radius - 60));
        painter.Ellipse(new PaintPoint(centre.X + px, centre.Y + py), 16, 16, Index);
    }
}
