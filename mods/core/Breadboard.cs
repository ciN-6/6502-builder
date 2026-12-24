using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// The Breadboard of M1, an 830-point board: 63 columns, each with a strip of five holes (rows a to e)
/// above the centre groove and another (rows f to j) below it, and four continuous rails of 50 holes,
/// a + and a − rail along each long edge. A DIP straddles the groove, its pins in rows e and f.
/// Its second grade, the powered breadboard, has six holes a strip (rows a to f above the groove, g to l below,
/// two rows taller) and holds its + rails at 5 V and its − rails at ground while the workbench is on. That is a supply: it burns
/// out when a net it holds is held at the other level too, and then it is an ordinary breadboard.
/// </summary>
/// <remarks>
/// Holes are named by row and column from 1, as printed on the board (<c>a1</c>, <c>j63</c>; <c>l63</c> at the
/// powered grade), and rail holes by rail and position from 1 (<c>tp1</c> to <c>tp50</c> for the top + rail; <c>tn</c>,
/// <c>bp</c> and <c>bn</c> for the others). Positions are from the top left corner of the top + rail's column 1.
/// </remarks>
public static class Breadboard
{
    /// <summary>How many columns of strips the board has.</summary>
    public const int Columns = 63;

    /// <summary>How many holes each rail has.</summary>
    public const int RailHoles = 50;

    /// <summary>The id of the grade with six holes a strip and rails held at 5 V and ground.</summary>
    public const string PoweredGradeId = "powered";

    /// <summary>The data of the part.</summary>
    public static PartData Data { get; } = Create();

    /// <summary>The y of the first row of strips, in mils, at both grades.</summary>
    internal const int TopRowY = 3 * Package.PinPitchMils;

    /// <summary>The distance in mils from the last row above the groove to the first below it, at both grades: a narrow DIP's width.</summary>
    internal const int GrooveMils = 3 * Package.PinPitchMils;

    /// <summary>Where the bottom rails sit at the grade, y in mils.</summary>
    internal static int BottomRailY(bool powered) =>
        TopRowY + (powered ? 5 : 4) * Package.PinPitchMils + GrooveMils + (powered ? 5 : 4) * Package.PinPitchMils + 2 * Package.PinPitchMils;

    private static PartData Create()
    {
        var (holes, groups) = Layout(powered: false);
        var (poweredHoles, poweredGroups) = Layout(powered: true);

        return new PartData(
            "core.breadboard",
            "core.part.breadboard",
            [],
            new BoardPackage(),
            new Money(500),
            grades:
            [
                new GradeData(PartData.StandardGradeId, "core.part.breadboard", new Money(500)),
                new GradeData(PoweredGradeId, "core.part.breadboard.grade.powered", new Money(1200))
                {
                    Holes = poweredHoles,
                    HoleGroups = poweredGroups,
                    Supply = new SupplyData("core.supply.powered-breadboard", PowerModule.MaxAmperes, PowerModule.ShortCircuitAmperes),
                },
            ],
            holes: holes,
            holeGroups: groups,
            drawing: new BreadboardDrawing());
    }

    /// <summary>The holes and the hole groups of the board at a grade.</summary>
    internal static (List<HoleData> Holes, List<HoleGroupData> Groups) Layout(bool powered)
    {
        const int pitch = Package.PinPitchMils;
        var holes = new List<HoleData>(Columns * 12 + 4 * RailHoles);
        var groups = new List<HoleGroupData>(Columns * 2 + 4);

        // Rows a to e (a to f when powered), then the groove (the last row above it and the first below it are a
        // narrow DIP's width apart), then rows f to j (g to l).
        var topRows = powered ? "abcdef" : "abcde";
        var bottomRows = powered ? "ghijkl" : "fghij";
        var bottomRowY = TopRowY + (topRows.Length - 1) * pitch + GrooveMils;

        for (var column = 1; column <= Columns; column++)
        {
            groups.Add(Strip(holes, topRows, column, TopRowY));
            groups.Add(Strip(holes, bottomRows, column, bottomRowY));
        }

        var bottomRailY = BottomRailY(powered);
        groups.Add(Rail(holes, "tp", 0, powered ? HoleLevel.FiveVolts : null));
        groups.Add(Rail(holes, "tn", pitch, powered ? HoleLevel.Ground : null));
        groups.Add(Rail(holes, "bp", bottomRailY, powered ? HoleLevel.FiveVolts : null));
        groups.Add(Rail(holes, "bn", bottomRailY + pitch, powered ? HoleLevel.Ground : null));
        return (holes, groups);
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
    private static HoleGroupData Rail(List<HoleData> holes, string rail, int y, HoleLevel? level)
    {
        const int span = RailHoles + RailHoles / 5 - 1;
        const int firstColumn = (Columns - span) / 2;

        var names = new string[RailHoles];
        for (var i = 0; i < RailHoles; i++)
        {
            names[i] = $"{rail}{i + 1}";
            holes.Add(new HoleData(names[i], (firstColumn + i + i / 5) * Package.PinPitchMils, y));
        }
        return new HoleGroupData(names) { Level = level };
    }
}
