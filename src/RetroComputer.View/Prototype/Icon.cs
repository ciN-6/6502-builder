// PROTOTYPE, to throw away (#321): the icons, variant 3 as decided: an 8x8 drawing in pixels of 2, the grain of the frames.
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
    }

    public string Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public bool? On { get => GetValue(OnProperty); set => SetValue(OnProperty, value); }
    public IBrush? Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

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

    public override void Render(DrawingContext context)
    {
        if (Foreground is not { } brush) return;
        var on = On == true;
        for (var y = 0; y < 8; y++)
            for (var x = 0; x < 8; x++)
                if (Lit(Kind, on, x, y)) context.FillRectangle(brush, new Rect(x * 2, y * 2, 2, 2));
    }

    private static bool Lit(string kind, bool on, int x, int y)
    {
        switch (kind)
        {
            case "redo": return Lit("undo", on, 7 - x, y);
            case "ref": return Lit("hand", on, 7 - x, y);
            case "prev": return Lit("section", false, 7 - x, y);
            case "down": return Lit("section", true, x, y);
            case "up": return Lit("section", true, x, 7 - y);
            case "drawer-right": return Lit("drawer-left", on, 7 - x, y);
            case "drawer-bottom": return Lit("drawer-top", on, x, 7 - y);
            case "drawer-top": return Lit("drawer-left", on, y, x);
        }

        if (Big.TryGetValue(on ? kind + "-on" : kind, out var rows) || Big.TryGetValue(kind, out rows))
            return rows[y][x] == '#';
        var edge = x is 0 or 7 || y is 0 or 7;
        return kind switch
        {
            "drawer-left" => edge || (on ? x < 4 : x == 3),
            "plus" => (x is 3 or 4 && y is > 0 and < 7) || (y is 3 or 4 && x is > 0 and < 7),
            "minus" => y is 3 or 4 && x is > 0 and < 7,
            "fit" => edge && (x < 3 || x > 4) && (y < 3 || y > 4),
            "box" => edge,
            _ => false,
        };
    }
}
