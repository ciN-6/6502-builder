using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The Breadboard of M1, an 830-point board: 63 columns, each with a strip of five holes (rows a to e)
/// above the centre groove and another (rows f to j) below it, and four continuous rails of 50 holes,
/// a + and a − rail along each long edge. A DIP straddles the groove, its pins in rows e and f.
/// </summary>
/// <remarks>
/// Holes are named by row and column from 1, as printed on the board (<c>a1</c>, <c>j63</c>), and rail
/// holes by rail and position from 1 (<c>tp1</c> to <c>tp50</c> for the top + rail; <c>tn</c>, <c>bp</c>
/// and <c>bn</c> for the others). Positions are from the top left corner of the top + rail's column 1.
/// </remarks>
public static class Breadboard
{
    /// <summary>How many columns of strips the board has.</summary>
    public const int Columns = 63;

    /// <summary>How many holes each rail has.</summary>
    public const int RailHoles = 50;

    /// <summary>The data of the part.</summary>
    public static PartData Data { get; } = Create();

    private static PartData Create()
    {
        const int pitch = Package.PinPitchMils;
        var holes = new List<HoleData>(Columns * 10 + 4 * RailHoles);
        var groups = new List<HoleGroupData>(Columns * 2 + 4);

        // Rows a to e, then the groove (rows e and f are a narrow DIP's width apart), then rows f to j.
        const string topRows = "abcde", bottomRows = "fghij";
        const int topRowY = 3 * pitch;
        const int bottomRowY = topRowY + 4 * pitch + 3 * pitch;

        for (var column = 1; column <= Columns; column++)
        {
            groups.Add(Strip(holes, topRows, column, topRowY));
            groups.Add(Strip(holes, bottomRows, column, bottomRowY));
        }

        const int bottomRailY = bottomRowY + 4 * pitch + 2 * pitch;
        groups.Add(Rail(holes, "tp", 0));
        groups.Add(Rail(holes, "tn", pitch));
        groups.Add(Rail(holes, "bp", bottomRailY));
        groups.Add(Rail(holes, "bn", bottomRailY + pitch));

        return new PartData(
            "core.breadboard",
            "core.part.breadboard",
            [],
            new BoardPackage(),
            new Money(500),
            holes: holes,
            holeGroups: groups,
            drawing: new BreadboardDrawing());
    }

    private static HoleGroupData Strip(List<HoleData> holes, string rows, int column, int firstRowY)
    {
        var names = new string[rows.Length];
        for (var row = 0; row < rows.Length; row++)
        {
            names[row] = $"{rows[row]}{column}";
            holes.Add(new HoleData(names[row], (column - 1) * Package.PinPitchMils, firstRowY + row * Package.PinPitchMils));
        }
        return new HoleGroupData(names);
    }

    /// <summary>A rail's holes go in groups of five, a column left empty between groups, centred on the columns.</summary>
    private static HoleGroupData Rail(List<HoleData> holes, string rail, int y)
    {
        const int span = RailHoles + RailHoles / 5 - 1;
        const int firstColumn = (Columns - span) / 2;

        var names = new string[RailHoles];
        for (var i = 0; i < RailHoles; i++)
        {
            names[i] = $"{rail}{i + 1}";
            holes.Add(new HoleData(names[i], (firstColumn + i + i / 5) * Package.PinPitchMils, y));
        }
        return new HoleGroupData(names);
    }
}
