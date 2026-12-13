// PROTOTYPE, jetable. Géométrie d'écran de la plaque : propre à la vue.
using Godot;
using Proto.Core;

namespace Proto.View;

public static class Geo
{
    public const float Pitch = 26;
    public static readonly Vector2 Origin = new(36, 150);

    static int RowSlot(int row) => row switch
    {
        <= Board.TopMinus => row,
        <= Board.RowE => row + 1,
        <= Board.RowJ => row + 2,
        _ => row + 3,
    };

    public static Vector2 Pos(Hole h) => Origin + new Vector2(h.Col * Pitch, RowSlot(h.Row) * Pitch);
    public static float RowY(int row) => Origin.Y + RowSlot(row) * Pitch;

    public static Hole? HoleAt(Vector2 p)
    {
        for (int row = 0; row < Board.Rows; row++)
            for (int col = 0; col < Board.Cols; col++)
            {
                var h = new Hole(col, row);
                if (Pos(h).DistanceTo(p) < Pitch * 0.45f) return h;
            }
        return null;
    }

    public static readonly Color High = new(0.92f, 0.22f, 0.2f);
    public static readonly Color Low = new(0.2f, 0.42f, 0.95f);
    public static readonly Color Floating = new(0.6f, 0.6f, 0.6f);
    public static readonly Color Conflict = new(0.95f, 0.2f, 0.95f);

    public static Color OfLevel(byte level) => level switch
    {
        Level.High => High,
        Level.Low => Low,
        Level.Z => Floating,
        _ => Conflict,
    };
}
