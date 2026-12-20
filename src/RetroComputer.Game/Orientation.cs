using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game;

/// <summary>
/// The Orientation of a part placed: which way it is turned on the workbench, in quarter turns clockwise as seen on
/// screen, around its origin (<see cref="IPainter"/>). Its value is the angle in degrees.
/// </summary>
public enum Orientation
{
    /// <summary>As its data draws it: a DIP's pin 1 bottom left.</summary>
    None = 0,

    /// <summary>A quarter turn clockwise.</summary>
    Quarter = 90,

    /// <summary>A half turn.</summary>
    Half = 180,

    /// <summary>Three quarter turns clockwise, a quarter turn the other way.</summary>
    ThreeQuarters = 270,
}

/// <summary>
/// The one rotation of the game, shared by the rules layer (where a hole is, a socket, how far apart two leads are)
/// and the view (pins, holes, bodies, controls and drawings). Points are in the part's own coordinates, thousandths of an
/// inch from its origin, y going down as on screen; a quarter turn takes (x, y) to (−y, x). Whole numbers stay whole.
/// </summary>
public static class Orientations
{
    /// <summary>The four orientations, a quarter turn apart, from <see cref="Orientation.None"/>.</summary>
    public static IReadOnlyList<Orientation> All { get; } = [Orientation.None, Orientation.Quarter, Orientation.Half, Orientation.ThreeQuarters];

    /// <summary>Whether a value is one of the four orientations.</summary>
    public static bool IsDefined(int degrees) => degrees is 0 or 90 or 180 or 270;

    /// <summary>How many quarter turns clockwise, 0 to 3.</summary>
    public static int QuarterTurns(this Orientation orientation) => (int)orientation / 90;

    /// <summary>The orientation <paramref name="quarterTurns"/> further clockwise, or anticlockwise when negative.</summary>
    public static Orientation Turned(this Orientation orientation, int quarterTurns) =>
        (Orientation)((((orientation.QuarterTurns() + quarterTurns) % 4) + 4) % 4 * 90);

    /// <summary>Whether it swaps across and down: a quarter turn either way.</summary>
    public static bool SwapsAxes(this Orientation orientation) => orientation.QuarterTurns() % 2 == 1;

    /// <summary>A point of the part turned by the orientation, around the part's origin.</summary>
    public static (double X, double Y) Rotate(this Orientation orientation, double x, double y) => orientation switch
    {
        Orientation.Quarter => (-y, x),
        Orientation.Half => (-x, -y),
        Orientation.ThreeQuarters => (y, -x),
        _ => (x, y),
    };

    /// <summary>A point turned back: the point of the part that the orientation takes to (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public static (double X, double Y) Unrotate(this Orientation orientation, double x, double y) =>
        orientation.Turned(-orientation.QuarterTurns() * 2).Rotate(x, y);

    /// <inheritdoc cref="Rotate(Orientation, double, double)"/>
    public static PaintPoint Rotate(this Orientation orientation, PaintPoint point)
    {
        var (x, y) = orientation.Rotate(point.X, point.Y);
        return new PaintPoint(x, y);
    }

    /// <inheritdoc cref="Unrotate(Orientation, double, double)"/>
    public static PaintPoint Unrotate(this Orientation orientation, PaintPoint point)
    {
        var (x, y) = orientation.Unrotate(point.X, point.Y);
        return new PaintPoint(x, y);
    }

    /// <inheritdoc cref="Rotate(Orientation, double, double)"/>
    public static WorkbenchPoint Rotate(this Orientation orientation, WorkbenchPoint point)
    {
        var (x, y) = orientation.Rotate(point.XMils, point.YMils);
        return new WorkbenchPoint((int)x, (int)y);
    }

    /// <summary>A rectangle of the part turned by the orientation: a quarter turn keeps it square to the axes.</summary>
    public static PaintRectangle Rotate(this Orientation orientation, PaintRectangle rectangle)
    {
        var a = orientation.Rotate(new PaintPoint(rectangle.X, rectangle.Y));
        var b = orientation.Rotate(new PaintPoint(rectangle.Right, rectangle.Bottom));
        return PaintRectangle.Between(a, b);
    }
}
