using RetroComputer.Game.Logic;
using RetroComputer.Modding;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// What the view shows of a chip that heats, for every part with no code of its own: its body reddens as its Heat
/// (<see cref="Snapshot.Heats"/>) rises, and fades as it cools. It says nothing and shows no tooltip (ADR-0004: the game does not
/// name the mistake). A chip that burnt out is no longer red (it has its mark), and nothing is red once the power is off, since
/// the Heat is then 0. The redness is a function of the last snapshot's Heat alone, so it needs no clock.
/// </summary>
public sealed class ChipRedness
{
    /// <summary>How opaque the red is over a chip about to burn out.</summary>
    public const byte MaxAlpha = 0xB0;

    private static readonly PaintColor Red = new(0xE8, 0x1E, 0x1E);

    private readonly List<(int PlacedId, float Heat)> _hot = [];
    private WorkbenchLayout _layout = WorkbenchLayout.Empty;

    /// <summary>Takes a snapshot's Heats: the chips between cold and burnt out.</summary>
    public void Take(Snapshot snapshot, WorkbenchLayout layout)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _layout = layout;
        _hot.Clear();
        if (!snapshot.IsPowered)
            return;
        var heats = snapshot.Heats;
        var parts = snapshot.Topology.Parts;
        for (var p = 0; p < parts.Length && p < heats.Length; p++)
        {
            if (heats[p] > 0 && !parts[p].IsWholeBurnt)
                _hot.Add((parts[p].Part.Id, Math.Min(heats[p], 1f)));
        }
    }

    /// <summary>Draws the red over each chip heated, on a painter in the workbench's coordinates.</summary>
    public void Draw(IPainter workbench)
    {
        foreach (var (placedId, heat) in _hot)
        {
            if (_layout.Part(placedId) is { } part)
                workbench.Rectangle(part.Bounds, Red.WithAlpha((byte)(MaxAlpha * heat)), null, cornerRadius: 20);
        }
    }
}
