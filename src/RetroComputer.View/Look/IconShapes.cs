namespace RetroComputer.View.Look;

/// <summary>The drawings of the icons: 8 rows of 8 cells, <c>#</c> lit and <c>.</c> not.</summary>
public static class IconShapes
{
    /// <summary>The side of the grid, in cells.</summary>
    public const int Cells = 8;

    private static readonly Dictionary<(IconKind, bool), IReadOnlyList<string>> Shapes = Build();

    /// <summary>The 8 rows of <paramref name="kind"/>; <paramref name="on"/> picks the open, checked or on shape of a kind that has two.</summary>
    public static IReadOnlyList<string> Rows(IconKind kind, bool on) =>
        Shapes.TryGetValue((kind, on), out var rows) ? rows : Shapes[(kind, false)];

    private static Dictionary<(IconKind, bool), IReadOnlyList<string>> Build()
    {
        var shapes = new Dictionary<(IconKind, bool), IReadOnlyList<string>>();

        void Add(IconKind kind, string[] rows) => shapes[(kind, false)] = rows;
        void AddOn(IconKind kind, string[] rows) => shapes[(kind, true)] = rows;

        string[] undo =
        [
            "..#.....",
            ".##.....",
            "#######.",
            ".##...##",
            "..#....#",
            ".......#",
            "......##",
            "..#####.",
        ];
        Add(IconKind.Undo, undo);
        Add(IconKind.Redo, Mirror(undo));

        // A Drawer's toggle: the screen's frame, with the Drawer's edge as a single line when closed and a solid strip when open.
        string[] drawerClosed =
        [
            "########",
            "#.#....#",
            "#.#....#",
            "#.#....#",
            "#.#....#",
            "#.#....#",
            "#.#....#",
            "########",
        ];
        string[] drawerOpen =
        [
            "########",
            "###....#",
            "###....#",
            "###....#",
            "###....#",
            "###....#",
            "###....#",
            "########",
        ];
        Add(IconKind.DrawerLeft, drawerClosed);
        AddOn(IconKind.DrawerLeft, drawerOpen);
        Add(IconKind.DrawerRight, Mirror(drawerClosed));
        AddOn(IconKind.DrawerRight, Mirror(drawerOpen));
        Add(IconKind.DrawerTop, Transpose(drawerClosed));
        AddOn(IconKind.DrawerTop, Transpose(drawerOpen));
        Add(IconKind.DrawerBottom, [.. Transpose(drawerClosed).Reverse()]);
        AddOn(IconKind.DrawerBottom, [.. Transpose(drawerOpen).Reverse()]);

        Add(IconKind.Power, ["...##...", ".#.##.#.", "##.##.##", "#..##..#", "#......#", "##....##", ".######.", "..####.."]);
        Add(IconKind.Plus, ["........", "...##...", "...##...", ".######.", ".######.", "...##...", "...##...", "........"]);
        Add(IconKind.Minus, ["........", "........", "........", ".######.", ".######.", "........", "........", "........"]);
        Add(IconKind.Close, ["........", ".##..##.", "..####..", "...##...", "...##...", "..####..", ".##..##.", "........"]);
        Add(IconKind.Fit, ["###..###", "#......#", "#......#", "........", "........", "#......#", "#......#", "###..###"]);
        Add(IconKind.Check, ["........", ".......#", "......##", "#....##.", "##..##..", ".####...", "..##....", "........"]);

        Add(IconKind.Box, ["########", "#......#", "#......#", "#......#", "#......#", "#......#", "#......#", "########"]);
        AddOn(IconKind.Box, ["########", "#......#", "#......#", "#....#.#", "#.#.#..#", "#..#...#", "#......#", "########"]);
        Add(IconKind.Radio, ["..####..", ".#....#.", "#......#", "#......#", "#......#", "#......#", ".#....#.", "..####.."]);
        AddOn(IconKind.Radio, ["..####..", ".#....#.", "#..##..#", "#.####.#", "#.####.#", "#..##..#", ".#....#.", "..####.."]);

        string[] right = ["..#.....", "..##....", "..###...", "..####..", "..####..", "..###...", "..##....", "..#....."];
        string[] down = ["........", "........", "########", ".######.", "..####..", "...##...", "........", "........"];
        Add(IconKind.Section, right);
        AddOn(IconKind.Section, down);
        Add(IconKind.Down, down);
        Add(IconKind.Hand, right);
        Add(IconKind.Ref, Mirror(right));

        Add(IconKind.Alert, ["...##...", "...##...", "...##...", "...##...", "...##...", "........", "...##...", "...##..."]);
        Add(IconKind.News, ["...##...", "...##...", "########", ".######.", "..####..", "..####..", ".##..##.", ".#....#."]);

        return shapes;
    }

    private static string[] Mirror(string[] rows) => [.. rows.Select(row => new string(row.Reverse().ToArray()))];

    private static string[] Transpose(string[] rows) =>
        [.. Enumerable.Range(0, Cells).Select(y => new string(Enumerable.Range(0, Cells).Select(x => rows[x][y]).ToArray()))];
}
