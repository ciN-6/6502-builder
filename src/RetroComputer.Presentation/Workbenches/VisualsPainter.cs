using RetroComputer.Game.Logic;
using RetroComputer.Modding;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// Draws what the parts' visual channels show, such as an LED's glow: each part with visual channels and a drawing gets
/// its values of the last snapshot taken, averaged since the one before (<see cref="IPartDrawing.DrawVisuals"/>). A
/// drawing that throws is written to the view's log, and its part's visuals are not drawn again.
/// </summary>
public sealed class VisualsPainter(ViewLog log)
{
    private readonly HashSet<int> _failed = [];
    private WorkbenchLayout _layout = WorkbenchLayout.Empty;
    private float[] _visuals = [];
    private bool _powered;

    /// <summary>Takes a snapshot's visual values, copied: the snapshot is not kept past its next read.</summary>
    public void Take(Snapshot snapshot, WorkbenchLayout layout)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _layout = layout;
        _powered = snapshot.IsPowered;
        var values = snapshot.PartVisuals;
        if (_visuals.Length != values.Length)
            _visuals = new float[values.Length];
        values.CopyTo(_visuals);
    }

    /// <summary>Draws the visuals taken last on a painter in the workbench's coordinates; nothing while switched off.</summary>
    public void Draw(IPainter workbench)
    {
        if (!_powered)
            return;
        foreach (var part in _layout.Parts)
        {
            var data = part.Part.Data;
            var count = data.VisualChannels.Count;
            if (count == 0 || data.Drawing is not { } drawing || _failed.Contains(part.Part.Part.Id)
                || part.Part.VisualOffset + count > _visuals.Length)
                continue;

            var values = new double[count];
            for (var c = 0; c < count; c++)
                values[c] = _visuals[part.Part.VisualOffset + c];
            var painter = new PartPainter(workbench, part.Origin, part.Pins, part.Part.ControlValues, data.Grade(part.Part.Part.Grade), values, part.Orientation);
            try
            {
                drawing.DrawVisuals(painter);
            }
            catch (Exception exception)
            {
                _failed.Add(part.Part.Part.Id);
                log.Write(new PartDrawingFailed(data.ModId, data.Id, part.Part.Part.Id, exception));
            }
        }
    }
}
