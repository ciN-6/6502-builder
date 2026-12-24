using System.Runtime.CompilerServices;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Game;

/// <summary>
/// Where the things of a build are on the workbench, in thousandths of an inch: what the rules layer measures, the reach of a
/// part's leads, a row of plugs, and what an edge travelling a wire or a probe with its ground far off take their distances from.
/// </summary>
internal static class BuildGeometry
{
    /// <summary>
    /// The holes of each list of holes by name, made the first time one is asked for: every recompilation asks for the place
    /// of every wire's end and planted pin, among a breadboard's 830 holes.
    /// </summary>
    private static readonly ConditionalWeakTable<IReadOnlyList<HoleData>, Dictionary<string, HoleData>> ByName = new();

    private static HoleData Hole(PartData data, string? grade, string name) =>
        ByName.GetValue(data.HolesAt(grade), static holes => holes.ToDictionary(hole => hole.Name, StringComparer.Ordinal))[name];

    /// <summary>Where a planted pin is: its hole.</summary>
    public static (double X, double Y) At(Build build, Func<string, PartData> data, PlantedPin pin)
    {
        build.TryGetPart(pin.HolderId, out var holder);
        var hole = Hole(data(holder!.PartId), holder.Grade, pin.Hole);
        var (x, y) = holder.Orientation.Rotate(hole.XMils, hole.YMils);
        return (holder.Position.XMils + x, holder.Position.YMils + y);
    }

    /// <summary>Where a plug is: its hole, or its pin, planted or loose.</summary>
    public static (double X, double Y) PlugAt(Build build, Func<string, PartData> data, CircuitPoint plug)
    {
        build.TryGetPart(plug.PartId, out var holder);
        var holderData = data(holder!.PartId);
        (double X, double Y) offset;
        if (plug.Hole is not null)
        {
            var hole = Hole(holderData, holder.Grade, plug.Hole);
            offset = (hole.XMils, hole.YMils);
        }
        else if (holder.PlantedPins.FirstOrDefault(each => each.Pin == plug.Pin) is { Hole: not null } planted)
        {
            return At(build, data, planted);
        }
        else
        {
            var pin = PinLayout.Offsets(holderData)[plug.Pin - 1];
            offset = (pin.X, pin.Y);
        }
        var (x, y) = holder.Orientation.Rotate(offset.X, offset.Y);
        return (holder.Position.XMils + x, holder.Position.YMils + y);
    }

    /// <summary>Where each pin of a part is, pin <c>n</c> at index <c>n − 1</c>.</summary>
    public static IReadOnlyList<WorkbenchPoint> PinPlaces(Build build, Func<string, PartData> data, PlacedPart part)
    {
        var offsets = PinLayout.Offsets(data(part.PartId));
        var places = new WorkbenchPoint[offsets.Length];
        for (var pin = 0; pin < places.Length; pin++)
        {
            var (x, y) = part.Orientation.Rotate(offsets[pin].X, offsets[pin].Y);
            places[pin] = Whole((part.Position.XMils + x, part.Position.YMils + y));
        }
        foreach (var planted in part.PlantedPins)
            places[planted.Pin - 1] = Whole(At(build, data, planted));
        return places;
    }

    /// <summary>
    /// How long a wire is: straight from one end to each of its Bends to the other end, by its first plugs, never the curve it
    /// is drawn along, whose sag does not count.
    /// </summary>
    public static int LengthMils(Build build, Func<string, PartData> data, PlacedWire wire)
    {
        var (x, y) = PlugAt(build, data, wire.From.First);
        var length = 0.0;
        foreach (var bend in wire.Bends)
        {
            Go(bend.XMils, bend.YMils);
        }
        var (toX, toY) = PlugAt(build, data, wire.To.First);
        Go(toX, toY);
        return (int)Math.Round(length);

        void Go(double nextX, double nextY)
        {
            length += Math.Sqrt((nextX - x) * (nextX - x) + (nextY - y) * (nextY - y));
            (x, y) = (nextX, nextY);
        }
    }

    private static WorkbenchPoint Whole((double X, double Y) point) => new((int)Math.Round(point.X), (int)Math.Round(point.Y));
}
