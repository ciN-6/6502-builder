// PROTOTYPE, jetable. Couche statique : la plaque, dessinée une seule fois.
using Godot;
using Proto.Core;

namespace Proto.View;

public partial class BoardLayer : Node2D
{
    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        var topLeft = Geo.Pos(new Hole(0, 0)) - new Vector2(18, 18);
        var bottomRight = Geo.Pos(new Hole(Board.Cols - 1, Board.Rows - 1)) + new Vector2(18, 18);
        DrawRect(new Rect2(topLeft, bottomRight - topLeft), new Color(0.93f, 0.91f, 0.84f));
        float channelY = (Geo.RowY(Board.RowE) + Geo.RowY(Board.RowF)) / 2;
        DrawRect(new Rect2(topLeft.X, channelY - 4, bottomRight.X - topLeft.X, 8), new Color(0.82f, 0.8f, 0.73f));

        foreach (var (row, color) in new[] { (Board.TopPlus, Geo.High), (Board.TopMinus, Geo.Low), (Board.BottomPlus, Geo.High), (Board.BottomMinus, Geo.Low) })
        {
            float y = Geo.RowY(row) + (row is Board.TopPlus or Board.BottomPlus ? -9 : 9);
            DrawLine(new Vector2(topLeft.X + 6, y), new Vector2(bottomRight.X - 6, y), color, 2);
            DrawString(font, new Vector2(topLeft.X - 14, Geo.RowY(row) + 5), row is Board.TopPlus or Board.BottomPlus ? "+" : "−", fontSize: 14, modulate: color);
        }

        for (int row = 0; row < Board.Rows; row++)
        {
            for (int col = 0; col < Board.Cols; col++)
                DrawRect(new Rect2(Geo.Pos(new Hole(col, row)) - new Vector2(3.5f, 3.5f), new Vector2(7, 7)), new Color(0.25f, 0.25f, 0.25f));
            if (!Board.IsRail(row))
                DrawString(font, new Vector2(topLeft.X - 14, Geo.RowY(row) + 5), ((char)('a' + row - Board.RowA)).ToString(), fontSize: 12, modulate: Colors.DimGray);
        }
        for (int col = 0; col < Board.Cols; col += 5)
            DrawString(font, Geo.Pos(new Hole(col, Board.RowA)) + new Vector2(-4, -14), (col + 1).ToString(), fontSize: 10, modulate: Colors.DimGray);
    }
}
