// PROTOTYPE, jetable. Couche d'état électrique : fils colorés par niveau, LED ; redessinée à chaque nouvel instantané.
using System.Diagnostics;
using Godot;
using Proto.Core;

namespace Proto.View;

public partial class StateLayer : Node2D
{
    Snapshot? _snapshot;
    public bool InstantLeds;
    public Hole? Pending;
    public double LastDrawMicroseconds { get; private set; }

    public void SetSnapshot(Snapshot snapshot)
    {
        _snapshot = snapshot;
        QueueRedraw();
    }

    Color NetColor(int net)
    {
        var s = _snapshot!;
        byte level = s.NetLevel[net];
        // Au-delà de ~20 Hz, l'état instantané clignote au hasard de l'échantillonnage : on montre la moyenne.
        if (InstantLeds || s.TargetHz < 20 || !s.Running || level >= Level.Z) return Geo.OfLevel(level);
        return Geo.Low.Lerp(Geo.High, s.NetDuty[net]);
    }

    public override void _Draw()
    {
        var watch = Stopwatch.StartNew();
        if (_snapshot is { } s)
        {
            var topology = s.Topology;
            foreach (var wire in topology.Wires)
            {
                var a = Geo.Pos(wire.A); var b = Geo.Pos(wire.B);
                DrawLine(a, b, new Color(0.1f, 0.1f, 0.1f), 5);
                DrawLine(a, b, NetColor(wire.Net), 3);
            }
            foreach (var part in topology.Parts)
            {
                if (part.Def.Kind != "led") continue;
                var anode = Geo.Pos(part.Pins[0]); var cathode = Geo.Pos(part.Pins[1]);
                var center = (anode + cathode) / 2;
                DrawLine(anode, center, new Color(0.7f, 0.7f, 0.72f), 2);
                DrawLine(cathode, center, new Color(0.7f, 0.7f, 0.72f), 2);
                float brightness = InstantLeds
                    ? (s.NetLevel[part.PinNets[0]] == Level.High && s.NetLevel[part.PinNets[1]] == Level.Low ? 1 : 0)
                    : s.Visuals[part.VisualOffset];
                if (brightness > 0) DrawCircle(center, 13, new Color(1, 0.2f, 0.1f, 0.35f * brightness));
                DrawCircle(center, 7, new Color(0.35f, 0.05f, 0.05f).Lerp(new Color(1, 0.25f, 0.15f), brightness));
            }
            foreach (var part in topology.Parts)
                if (part.Def.Footprint == Footprint.Dip)
                    for (int i = 0; i < part.Pins.Length; i++)
                        DrawCircle(Geo.Pos(part.Pins[i]), 3, NetColor(part.PinNets[i]));
        }
        if (Pending is { } pending) DrawArc(Geo.Pos(pending), 9, 0, Mathf.Tau, 20, Colors.Orange, 2);
        LastDrawMicroseconds = watch.Elapsed.TotalMicroseconds;
    }
}
