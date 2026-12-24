using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Integration.Tests;

/// <summary>Wires bent to a length, on the two breadboards of the reference builds, one 2.5 inches below the other.</summary>
internal static class BentWires
{
    /// <summary>Where a hole lies, on the upper board or, for <paramref name="lowerBoard"/>, on the lower one.</summary>
    public static (double X, double Y) At(CircuitPoint point, int lowerBoard)
    {
        var board = CoreMod.Loaded.Parts.TryGet("core.breadboard", out var part) ? part.Data : throw new InvalidOperationException();
        var hole = board.HolesAt(null).Single(each => each.Name == point.Hole);
        return (hole.XMils, hole.YMils + (point.PartId == lowerBoard ? 2500 : 0));
    }

    /// <summary>The one Bend that makes a wire between two holes the length asked for; none with no length.</summary>
    public static WorkbenchPoint[]? Bends(CircuitPoint from, CircuitPoint to, int? mils, int lowerBoard) =>
        mils is { } length ? [Bend(At(from, lowerBoard), At(to, lowerBoard), length)] : null;

    /// <summary>The point straight below the middle of two others that makes the way through it as long as asked.</summary>
    private static WorkbenchPoint Bend((double X, double Y) from, (double X, double Y) to, int length)
    {
        var (x, y) = (Math.Round((from.X + to.X) / 2), (from.Y + to.Y) / 2);
        double Through(double down) => Distance(from, (x, y + down)) + Distance((x, y + down), to);
        Assert.True(Through(0) <= length, $"The holes are farther apart than {length} mils.");
        var (low, high) = (0.0, (double)length);
        for (var i = 0; i < 60; i++)
        {
            var middle = (low + high) / 2;
            (low, high) = Through(middle) < length ? (middle, high) : (low, middle);
        }
        var bend = new WorkbenchPoint((int)x, (int)Math.Round(y + low));
        Assert.InRange(Distance(from, (bend.XMils, bend.YMils)) + Distance((bend.XMils, bend.YMils), to), length - 2, length + 2);
        return bend;

        static double Distance((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    }
}
