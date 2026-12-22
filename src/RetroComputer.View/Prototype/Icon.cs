// PROTOTYPE, to throw away (#321): one icon, drawn three ways: a character of Unscii 16, a 16x16 drawing in pixels of 1, or an
// 8x8 drawing in pixels of 2, the grain of the frames. Look.Form says which.
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace RetroComputer.View.Prototype;

public sealed class Icon : Control
{
    public static readonly StyledProperty<string> KindProperty = AvaloniaProperty.Register<Icon, string>(nameof(Kind), "");
    public static readonly StyledProperty<bool?> OnProperty = AvaloniaProperty.Register<Icon, bool?>(nameof(On), false);
    public static readonly StyledProperty<IBrush?> ForegroundProperty = TextElement.ForegroundProperty.AddOwner<Icon>();

    static Icon() => AffectsRender<Icon>(KindProperty, OnProperty, ForegroundProperty);

    public Icon()
    {
        Width = Height = 16;
        AttachedToVisualTree += (_, _) => Look.Changed += InvalidateVisual;
        DetachedFromVisualTree += (_, _) => Look.Changed -= InvalidateVisual;
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Alias);
    }

    public string Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public bool? On { get => GetValue(OnProperty); set => SetValue(OnProperty, value); }
    public IBrush? Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    private static readonly Dictionary<string, (string Off, string On)> Characters = new()
    {
        ["undo"] = ("←", "←"), ["redo"] = ("→", "→"),
        ["drawer-left"] = ("□", "◧"), ["drawer-right"] = ("□", "◨"), ["drawer-top"] = ("□", "⬒"), ["drawer-bottom"] = ("□", "⬓"),
        ["plus"] = ("+", "+"), ["minus"] = ("−", "−"), ["fit"] = ("▣", "▣"), ["power"] = ("○", "●"),
        ["check"] = ("✓", "✓"), ["section"] = ("▸", "▾"), ["down"] = ("▾", "▾"), ["alert"] = ("!", "!"), ["news"] = ("★", "★"),
        ["hand"] = ("►", "►"), ["ref"] = ("◄", "◄"), ["box"] = ("☐", "☑"), ["radio"] = ("○", "◉"),
    };

    private static readonly Dictionary<string, string[]> Big = new()
    {
        ["undo"] = ["..#.....", ".##.....", "#######.", ".##...##", "..#....#", ".......#", "......##", "..#####."],
        ["power"] = ["...##...", ".#.##.#.", "##.##.##", "#..##..#", "#......#", "##....##", ".######.", "..####.."],
        ["check"] = ["........", ".......#", "......##", "#....##.", "##..##..", ".####...", "..##....", "........"],
        ["section"] = ["..#.....", "..##....", "..###...", "..####..", "..####..", "..###...", "..##....", "..#....."],
        ["section-on"] = ["........", "........", "########", ".######.", "..####..", "...##...", "........", "........"],
        ["alert"] = ["...##...", "...##...", "...##...", "...##...", "...##...", "........", "...##...", "...##..."],
        ["news"] = ["...##...", "...##...", "########", ".######.", "..####..", "..####..", ".##..##.", ".#....#."],
        ["hand"] = ["..#.....", "..##....", "..###...", "..####..", "..####..", "..###...", "..##....", "..#....."],
        ["box-on"] = ["########", "#......#", "#......#", "#....#.#", "#.#.#..#", "#..#...#", "#......#", "########"],
        ["radio"] = ["..####..", ".#....#.", "#......#", "#......#", "#......#", "#......#", ".#....#.", "..####.."],
        ["radio-on"] = ["..####..", ".#....#.", "#..##..#", "#.####.#", "#.####.#", "#..##..#", ".#....#.", "..####.."],
    };

    private static readonly Dictionary<string, string[]> Fine = new()
    {
        ["undo"] = ["", ".....#", "....##", "...##", "..##########", ".############", "..##.......###", "...##.......##", "....##.......##",
            ".....#.......##", ".............##", "............##", "...........###", ".....########", ".....######"],
        ["power"] = ["", ".......##", ".......##", "...##..##..##", "..##...##...##", ".##....##....##", ".##....##....##", "##.....##.....##",
            "##............##", "##............##", ".##..........##", ".##..........##", "..###......###", "....########", ".....######"],
        ["check"] = ["", "", "", ".............##", "............###", "...........###", "..........###", ".##......###", ".###....###", "..###..###",
            "...######", "....####", ".....##"],
        ["news"] = ["", ".......##", ".......##", "......####", "......####", ".##############", "..############", "...##########", "....########",
            "....########", "...##########", "...####..####", "..###......###", "..#..........#"],
        ["alert"] = ["", "......####", "......####", "......####", "......####", "......####", ".......##", ".......##", ".......##", "", "", ".......##", "......####", "......####", ".......##"],
    };

    public override void Render(DrawingContext context)
    {
        if (Foreground is not { } brush) return;
        var on = On == true;
        if (Look.Form == 0)
        {
            var text = new FormattedText(on ? Characters[Kind].On : Characters[Kind].Off, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface((FontFamily)Application.Current!.Resources["PixelFont"]!), 16, brush);
            context.DrawText(text, new Point(Math.Floor((16 - text.Width) / 2), 0));
            return;
        }
        var side = Look.Form == 1 ? 16 : 8;
        var grain = 16 / side;
        for (var y = 0; y < side; y++)
            for (var x = 0; x < side; x++)
                if (Lit(Kind, on, x, y, side)) context.FillRectangle(brush, new Rect(x * grain, y * grain, grain, grain));
    }

    private static bool Lit(string kind, bool on, int x, int y, int n)
    {
        if (kind is "redo") return Lit("undo", on, n - 1 - x, y, n);
        if (kind is "ref") return Lit("hand", on, n - 1 - x, y, n);
        if (kind is "drawer-right") return Lit("drawer-left", on, n - 1 - x, y, n);
        if (kind is "drawer-bottom") return Lit("drawer-top", on, x, n - 1 - y, n);
        if (kind is "drawer-top") return Lit("drawer-left", on, y, x, n);
        if (kind is "down") return Lit("section", true, x, y, n);
        var drawn = n == 8 ? Big : Fine;
        if (drawn.TryGetValue(on ? kind + "-on" : kind, out var rows) || drawn.TryGetValue(kind, out rows))
            return y < rows.Length && x < rows[y].Length && rows[y][x] == '#';
        var last = n - 1;
        bool Edge(int from) => x >= from && y >= from && x <= last - from && y <= last - from && (x == from || y == from || x == last - from || y == last - from);
        if (n == 8)
            return kind switch
            {
                "drawer-left" => Edge(0) || (on ? x < 4 : x == 3),
                "plus" => (x is 3 or 4 && y is > 0 and < 7) || (y is 3 or 4 && x is > 0 and < 7),
                "minus" => y is 3 or 4 && x is > 0 and < 7,
                "fit" => Edge(0) && (x < 3 || x > 4) && (y < 3 || y > 4),
                "box" => Edge(0) || (on && x is > 1 and < 6 && y is > 1 and < 6),
                _ => false,
            };
        double cx = x - 7.5, cy = y - 7.5, r = Math.Sqrt(cx * cx + cy * cy);
        return kind switch
        {
            "drawer-left" => Edge(1) || (x >= 1 && x <= 6 && y is >= 1 and <= 14 && (on || x == 6)),
            "plus" => (x is 7 or 8 && y is > 2 and < 13) || (y is 7 or 8 && x is > 2 and < 13),
            "minus" => y is 7 or 8 && x is > 2 and < 13,
            "fit" => Edge(1) && (x < 6 || x > 9) && (y < 6 || y > 9),
            "section" when on => y is >= 5 and <= 10 && Math.Abs(cx) <= 10.5 - y,
            "section" => x is >= 5 and <= 10 && Math.Abs(cy) <= 10.5 - x,
            "hand" => x is >= 2 and <= 13 && Math.Abs(cy) <= (13.5 - x) / 2 + 0.5,
            "box" => Edge(1) || (on && Lit("check", false, x, y, 16) && x is > 2 and < 13),
            "radio" => r is > 5.9 and < 7.1 || (on && r < 3.6),
            _ => false,
        };
    }
}
