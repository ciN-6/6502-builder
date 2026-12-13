// PROTOTYPE, jetable. Couche du Build : boîtiers des puces, redessinée seulement quand la Topology change.
using Godot;
using Proto.Core;

namespace Proto.View;

public partial class BuildLayer : Node2D
{
    Topology? _topology;
    public int Redraws { get; private set; }

    public void SetTopology(Topology topology)
    {
        _topology = topology;
        Redraws++;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_topology is null) return;
        var font = ThemeDB.FallbackFont;
        foreach (var part in _topology.Parts)
        {
            if (part.Def.Footprint != Footprint.Dip) continue;
            int n = part.Pins.Length / 2;
            var left = Geo.Pos(part.Pins[0]);
            var right = Geo.Pos(part.Pins[n - 1]);
            float top = Geo.RowY(Board.RowE) + 7, bottom = Geo.RowY(Board.RowF) - 7;
            var body = new Rect2(left.X - 10, top, right.X - left.X + 20, bottom - top);
            foreach (var pin in part.Pins)
            {
                var p = Geo.Pos(pin);
                DrawLine(p, new Vector2(p.X, p.Y < top ? top : bottom), new Color(0.7f, 0.7f, 0.72f), 3);
            }
            DrawRect(body, new Color(0.12f, 0.12f, 0.13f));
            DrawArc(new Vector2(body.Position.X, body.GetCenter().Y), 5, -Mathf.Pi / 2, Mathf.Pi / 2, 12, new Color(0.35f, 0.35f, 0.35f), 2);
            DrawString(font, new Vector2(body.Position.X + 10, body.GetCenter().Y + 5), part.Def.Marking, fontSize: 13, modulate: new Color(0.85f, 0.85f, 0.85f));
            for (int i = 0; i < part.Pins.Length; i++)
            {
                var p = Geo.Pos(part.Pins[i]);
                float y = p.Y < top ? top + 9 : bottom - 2;
                DrawString(font, new Vector2(p.X - 9, y), part.Def.Pins[i], HorizontalAlignment.Center, 18, 7, new Color(0.6f, 0.6f, 0.6f));
            }
        }
    }
}
