using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// A tactile push-button, <c>core.push-button</c>: four legs straddling the breadboard's groove, like a narrow DIP.
/// As on the real one, the legs facing each other across the groove are joined inside it, 1 with 4 and 2 with 3, so
/// each pair joins the two halves of its column; pressed, it joins both pairs, its two sides, into one net. It has no
/// chip: pressing it operates its control, which makes the contact (<see cref="ContactData"/>).
/// </summary>
public static class PushButton
{
    /// <summary>The control that presses it, by index.</summary>
    public const int Press = 0;

    /// <summary>The data of the part, as its data file <c>parts/push-button.json</c> declares it.</summary>
    public static PartData Data { get; } = new(
        "core.push-button",
        "core.part.push-button",
        [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive), new(3, "3", PinKind.Passive), new(4, "4", PinKind.Passive)],
        new DipPackage(4, DipWidth.Narrow),
        new Money(50),
        controls: [new ControlData("press", "core.part.push-button.press", ControlKind.PushButton, bounds: PushButtonDrawing.ActuatorBounds)],
        drawing: new PushButtonDrawing(),
        contacts: [new ContactData([1, 4]), new ContactData([2, 3]), new ContactData([1, 2], "press")]);
}

/// <summary>
/// What the <see cref="PushButton"/> draws over its package: a square black body hiding the DIP's, a screw-like
/// corner at each leg, and the round actuator in the middle, sunk and darker while it is pressed.
/// </summary>
public sealed class PushButtonDrawing : IPartDrawing
{
    /// <summary>Where the actuator lies, from pin 1: the player presses it there.</summary>
    public static readonly PaintRectangle ActuatorBounds = new(-30, -230, 160, 160);

    /// <summary>The square body, from pin 1, between its two rows of legs.</summary>
    public static readonly PaintRectangle BodyBounds = new(-70, -265, 240, 230);

    private static readonly PaintColor Body = new(0x2E, 0x2E, 0x32);
    private static readonly PaintColor BodyEdge = new(0x16, 0x16, 0x18);
    private static readonly PaintColor Corner = new(0xA8, 0xAC, 0xB2);
    private static readonly PaintColor Actuator = new(0x18, 0x18, 0x1A);
    private static readonly PaintColor ActuatorRim = new(0x60, 0x60, 0x66);
    private static readonly PaintColor ActuatorPressed = new(0x0A, 0x0A, 0x0A);

    public void Draw(IPainter painter)
    {
        var pressed = painter.Controls.Count > PushButton.Press && painter.Controls[PushButton.Press] == 1;

        painter.Rectangle(BodyBounds, Body, new PaintStroke(BodyEdge, 10), cornerRadius: 16);
        foreach (var (x, y) in (ReadOnlySpan<(double, double)>)[(BodyBounds.X + 28, BodyBounds.Y + 28), (BodyBounds.Right - 28, BodyBounds.Y + 28), (BodyBounds.X + 28, BodyBounds.Bottom - 28), (BodyBounds.Right - 28, BodyBounds.Bottom - 28)])
            painter.Ellipse(new PaintPoint(x, y), 14, 14, Corner);

        var centre = ActuatorBounds.Centre;
        var radius = ActuatorBounds.Width / 2;
        painter.Ellipse(centre, radius, radius, ActuatorRim);
        painter.Ellipse(centre, pressed ? radius - 22 : radius - 12, pressed ? radius - 22 : radius - 12, pressed ? ActuatorPressed : Actuator);
    }
}
