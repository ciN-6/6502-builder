// PROTOTYPE, jetable. Géométrie d'écran de la plaque et couleurs : propres à la vue.
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Proto.Core;

namespace AvaloniaVue;

public static class Geo
{
    public const double Pitch = 26;
    public static readonly Point Origin = new(36, 40);
    public static readonly Size WorldSize = new(36 + Board.Cols * Pitch + 30, 40 + 17 * Pitch + 30);

    static int RowSlot(int row) => row switch
    {
        <= Board.TopMinus => row,
        <= Board.RowE => row + 1,
        <= Board.RowJ => row + 2,
        _ => row + 3,
    };

    public static Point Pos(Hole h) => Origin + new Point(h.Col * Pitch, RowSlot(h.Row) * Pitch);
    public static double RowY(int row) => Origin.Y + RowSlot(row) * Pitch;

    public static Hole? HoleAt(Point p)
    {
        for (int row = 0; row < Board.Rows; row++)
            for (int col = 0; col < Board.Cols; col++)
            {
                var h = new Hole(col, row);
                var d = Pos(h) - p;
                if (Math.Sqrt(d.X * d.X + d.Y * d.Y) < Pitch * 0.45) return h;
            }
        return null;
    }

    public static readonly Color High = Color.FromRgb(235, 56, 51);
    public static readonly Color Low = Color.FromRgb(51, 107, 242);
    public static readonly Color Floating = Color.FromRgb(153, 153, 153);
    public static readonly Color Conflict = Color.FromRgb(242, 51, 242);

    public static Color OfLevel(byte level) => level switch
    {
        Level.High => High,
        Level.Low => Low,
        Level.Z => Floating,
        _ => Conflict,
    };

    public static Color Lerp(Color a, Color b, double t) => Color.FromArgb(
        (byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    // Pinceaux et stylos immuables, mis en cache : rien n'est alloué par image pour les couleurs fixes.
    static readonly Dictionary<(Color, double), IPen> Pens = [];
    static readonly Dictionary<Color, IBrush> Brushes = [];
    public static IBrush Brush(Color c) { if (!Brushes.TryGetValue(c, out var b)) Brushes[c] = b = new ImmutableSolidColorBrush(c); return b; }
    public static IPen Pen(Color c, double width) { if (!Pens.TryGetValue((c, width), out var p)) Pens[(c, width)] = p = new ImmutablePen(c.ToUInt32(), width); return p; }

    public static FormattedText Text(string text, double size, Color color) =>
        new(text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, size, Brush(color));
}
