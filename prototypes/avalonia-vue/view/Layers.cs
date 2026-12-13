// PROTOTYPE, jetable. Les couches de dessin, comme dans la version Godot :
//   BoardLayer : la plaque, enregistrée une seule fois (le compositeur garde la liste de dessin) ;
//   BuildLayer : boîtiers des puces, redessinée quand la Topology change ;
//   StateLayer : état électrique, redessinée à chaque instantané ;
//   SmokeLayer : particules de fumée au-dessus d'une Part en court-circuit.
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Proto.Core;

namespace AvaloniaVue;

public abstract class Layer : Control
{
    protected Layer() { Width = Geo.WorldSize.Width; Height = Geo.WorldSize.Height; IsHitTestVisible = false; }
}

public sealed class BoardLayer : Layer
{
    public int Renders { get; private set; }

    public override void Render(DrawingContext ctx)
    {
        Renders++;
        var topLeft = Geo.Pos(new Hole(0, 0)) - new Point(18, 18);
        var bottomRight = Geo.Pos(new Hole(Board.Cols - 1, Board.Rows - 1)) + new Point(18, 18);
        ctx.DrawRectangle(Geo.Brush(Color.FromRgb(237, 232, 214)), null, new Rect(topLeft, bottomRight), 6, 6);
        double channelY = (Geo.RowY(Board.RowE) + Geo.RowY(Board.RowF)) / 2;
        ctx.DrawRectangle(Geo.Brush(Color.FromRgb(209, 204, 186)), null, new Rect(topLeft.X, channelY - 4, bottomRight.X - topLeft.X, 8));

        foreach (var (row, color) in new[] { (Board.TopPlus, Geo.High), (Board.TopMinus, Geo.Low), (Board.BottomPlus, Geo.High), (Board.BottomMinus, Geo.Low) })
        {
            bool plus = row is Board.TopPlus or Board.BottomPlus;
            double y = Geo.RowY(row) + (plus ? -9 : 9);
            ctx.DrawLine(Geo.Pen(color, 2), new Point(topLeft.X + 6, y), new Point(bottomRight.X - 6, y));
            ctx.DrawText(Geo.Text(plus ? "+" : "−", 14, color), new Point(topLeft.X - 14, Geo.RowY(row) - 9));
        }
        var hole = Geo.Brush(Color.FromRgb(64, 64, 64));
        for (int row = 0; row < Board.Rows; row++)
        {
            for (int col = 0; col < Board.Cols; col++)
                ctx.DrawRectangle(hole, null, new Rect(Geo.Pos(new Hole(col, row)) - new Point(3.5, 3.5), new Size(7, 7)), 1, 1);
            if (!Board.IsRail(row))
                ctx.DrawText(Geo.Text(((char)('a' + row - Board.RowA)).ToString(), 11, Colors.DimGray), new Point(topLeft.X - 13, Geo.RowY(row) - 8));
        }
        for (int col = 0; col < Board.Cols; col += 5)
            ctx.DrawText(Geo.Text((col + 1).ToString(), 9, Colors.DimGray), Geo.Pos(new Hole(col, Board.RowA)) + new Point(-4, -22));
    }
}

public sealed class BuildLayer : Layer
{
    Topology? _topology;
    public int Renders { get; private set; }

    public void SetTopology(Topology topology) { _topology = topology; InvalidateVisual(); }

    public override void Render(DrawingContext ctx)
    {
        if (_topology is null) return;
        Renders++;
        foreach (var part in _topology.Parts)
        {
            if (part.Def.Footprint != Footprint.Dip) continue;
            var body = DipBody(part);
            foreach (var pin in part.Pins)
            {
                var p = Geo.Pos(pin);
                ctx.DrawLine(Geo.Pen(Color.FromRgb(179, 179, 184), 3), p, new Point(p.X, p.Y < body.Top ? body.Top : body.Bottom));
            }
            ctx.DrawRectangle(Geo.Brush(Color.FromRgb(31, 31, 33)), null, body, 2, 2);
            ctx.DrawGeometry(null, Geo.Pen(Color.FromRgb(90, 90, 90), 2),
                new EllipseGeometry(new Rect(body.X - 5, body.Center.Y - 5, 10, 10)) { });
            ctx.DrawText(Geo.Text(part.Def.Marking, 12, Color.FromRgb(217, 217, 217)), new Point(body.X + 10, body.Center.Y - 8));
            for (int i = 0; i < part.Pins.Length; i++)
            {
                var p = Geo.Pos(part.Pins[i]);
                var text = Geo.Text(part.Def.Pins[i], 6.5, Color.FromRgb(153, 153, 153));
                double y = p.Y < body.Top ? body.Top + 1 : body.Bottom - text.Height - 1;
                ctx.DrawText(text, new Point(p.X - text.Width / 2, y));
            }
        }
    }

    public static Rect DipBody(PartPlacement part)
    {
        int n = part.Pins.Length / 2;
        var left = Geo.Pos(part.Pins[0]);
        var right = Geo.Pos(part.Pins[n - 1]);
        double top = Geo.RowY(Board.RowE) + 7, bottom = Geo.RowY(Board.RowF) - 7;
        return new Rect(left.X - 10, top, right.X - left.X + 20, bottom - top);
    }
}

public sealed class StateLayer : Layer
{
    Snapshot? _snapshot;
    public bool InstantLeds;
    public Hole? Pending;
    public HashSet<int> HotParts = []; // indices dans Topology.Parts : Parts en surchauffe (rougeoient)
    public double Time;
    public double LastRenderMicroseconds { get; private set; }

    public void SetSnapshot(Snapshot snapshot) { _snapshot = snapshot; InvalidateVisual(); }

    Color NetColor(int net)
    {
        var s = _snapshot!;
        byte level = s.NetLevel[net];
        // Au-delà de ~20 Hz, l'état instantané clignote au hasard de l'échantillonnage : on montre la moyenne.
        if (InstantLeds || s.TargetHz < 20 || !s.Running || level >= Level.Z) return Geo.OfLevel(level);
        return Geo.Lerp(Geo.Low, Geo.High, Math.Round(s.NetDuty[net] * 32) / 32);
    }

    public override void Render(DrawingContext ctx)
    {
        var watch = Stopwatch.StartNew();
        if (_snapshot is { } s)
        {
            var topology = s.Topology;
            var outline = Geo.Pen(Color.FromRgb(26, 26, 26), 5);
            foreach (var wire in topology.Wires)
            {
                var a = Geo.Pos(wire.A); var b = Geo.Pos(wire.B);
                ctx.DrawLine(outline, a, b);
                ctx.DrawLine(Geo.Pen(NetColor(wire.Net), 3), a, b);
            }
            var lead = Geo.Pen(Color.FromRgb(179, 179, 184), 2);
            for (int index = 0; index < topology.Parts.Length; index++)
            {
                var part = topology.Parts[index];
                if (part.Def.Kind != "led") continue;
                var anode = Geo.Pos(part.Pins[0]); var cathode = Geo.Pos(part.Pins[1]);
                var center = (anode + cathode) / 2;
                ctx.DrawLine(lead, anode, center);
                ctx.DrawLine(lead, cathode, center);
                double brightness = InstantLeds
                    ? (s.NetLevel[part.PinNets[0]] == Level.High && s.NetLevel[part.PinNets[1]] == Level.Low ? 1 : 0)
                    : s.Visuals[part.VisualOffset];
                brightness = Math.Round(brightness * 32) / 32;
                if (brightness > 0) ctx.DrawEllipse(Geo.Brush(Color.FromArgb((byte)(90 * brightness), 255, 51, 26)), null, center, 13, 13);
                ctx.DrawEllipse(Geo.Brush(Geo.Lerp(Color.FromRgb(89, 13, 13), Color.FromRgb(255, 64, 38), brightness)), null, center, 7, 7);
            }
            for (int index = 0; index < topology.Parts.Length; index++)
            {
                var part = topology.Parts[index];
                if (part.Def.Footprint != Footprint.Dip) continue;
                for (int i = 0; i < part.Pins.Length; i++)
                    ctx.DrawEllipse(Geo.Brush(NetColor(part.PinNets[i])), null, Geo.Pos(part.Pins[i]), 3, 3);
                if (HotParts.Contains(index))
                {
                    double pulse = 0.45 + 0.25 * Math.Sin(Time * 9);
                    ctx.DrawRectangle(Geo.Brush(Color.FromArgb((byte)(255 * pulse), 230, 60, 20)), null, BuildLayer.DipBody(part), 2, 2);
                }
            }
        }
        if (Pending is { } pending) ctx.DrawEllipse(null, Geo.Pen(Colors.Orange, 2), Geo.Pos(pending), 9, 9);
        LastRenderMicroseconds = watch.Elapsed.TotalMicroseconds;
    }
}

public sealed class SmokeLayer : Layer
{
    struct Particle { public Point Pos; public Vector Vel; public double Age, Life, Size; }
    readonly Particle[] _particles = new Particle[400];
    int _count;
    readonly Random _random = new(6502);
    double _spawnDebt;
    public int Count => _count;

    static readonly IBrush Puff = new RadialGradientBrush
    {
        GradientStops = { new GradientStop(Color.FromArgb(170, 70, 70, 70), 0), new GradientStop(Color.FromArgb(0, 90, 90, 90), 1) },
    }.ToImmutable();

    /// emitters : rectangles des Parts qui fument. Retourne vrai s'il reste de la fumée à dessiner.
    public bool Update(double dt, IReadOnlyList<Rect> emitters)
    {
        for (int i = 0; i < _count; i++)
        {
            ref var p = ref _particles[i];
            p.Age += dt;
            if (p.Age >= p.Life) { _particles[i--] = _particles[--_count]; continue; }
            p.Vel += new Vector(Math.Sin(p.Age * 3 + p.Size) * 8, -12) * dt;
            p.Pos += p.Vel * dt;
        }
        _spawnDebt += dt * 60 * emitters.Count;
        while (_spawnDebt >= 1 && _count < _particles.Length && emitters.Count > 0)
        {
            _spawnDebt -= 1;
            var r = emitters[_random.Next(emitters.Count)];
            _particles[_count++] = new Particle
            {
                Pos = new Point(r.X + _random.NextDouble() * r.Width, r.Y + _random.NextDouble() * r.Height * 0.5),
                Vel = new Vector((_random.NextDouble() - 0.5) * 20, -25 - _random.NextDouble() * 25),
                Life = 1.6 + _random.NextDouble() * 1.2,
                Size = 5 + _random.NextDouble() * 5,
            };
        }
        if (emitters.Count == 0) _spawnDebt = 0;
        InvalidateVisual();
        return _count > 0;
    }

    public override void Render(DrawingContext ctx)
    {
        for (int i = 0; i < _count; i++)
        {
            ref var p = ref _particles[i];
            double t = p.Age / p.Life;
            double radius = p.Size * (1 + 3 * t);
            using (ctx.PushOpacity(1 - t))
                ctx.DrawEllipse(Puff, null, p.Pos, radius, radius);
        }
    }
}
