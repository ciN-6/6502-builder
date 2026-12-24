using RetroComputer.Game.Logic;
using RetroComputer.Modding;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// Draws what the parts' visual channels and readings show, such as an LED's glow or an LCD's screen: each part with visual
/// channels or a reading and a drawing gets its values of the last snapshot taken, the visuals averaged since the one before
/// (<see cref="IPartDrawing.DrawVisuals"/>), and what its drawing keeps from one frame to the next (<see cref="IPainter.State{T}"/>). A
/// drawing that throws is written to the view's log, and its part's visuals are not drawn again.
/// </summary>
public sealed class VisualsPainter(ViewLog log)
{
    private readonly HashSet<int> _failed = [];
    private WorkbenchLayout _layout = WorkbenchLayout.Empty;
    private readonly Dictionary<int, Dictionary<Type, object>> _states = [];
    private float[] _visuals = [];
    private double[] _readings = [];
    private float[] _overloads = [];
    private bool _powered;
    private readonly ChipRedness _redness = new();

    /// <summary>The smoke under way, by placed part: the view's time it started at, or NaN until the next draw tells it.</summary>
    private readonly Dictionary<int, double> _smokes = [];
    private readonly HashSet<int> _smokeFailed = [];

    /// <summary>Whether a part with a reading is drawn: its drawing changes with time, so the layer is drawn again at every frame.</summary>
    public bool IsAnimated =>
        _powered && (_smokes.Count > 0
            || _layout.Parts.Any(part => part.Part.Data.Reading is not null && part.Part.Data.Drawing is not null && !_failed.Contains(part.Part.Part.Id)));

    /// <summary>
    /// A part burnt out just now (the game's <c>PartBurntOut</c> event): its smoke starts at the next draw and lasts
    /// <see cref="BurnOutEffects.SmokeSeconds"/> of the view's clock. Only an event starts it: a build that comes back with
    /// parts burnt out shows their marks and no smoke.
    /// </summary>
    public void OnBurntOut(int placedId) => _smokes[placedId] = double.NaN;

    /// <summary>Takes a snapshot's visual values, copied: the snapshot is not kept past its next read.</summary>
    public void Take(Snapshot snapshot, WorkbenchLayout layout)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _layout = layout;
        _powered = snapshot.IsPowered;
        _redness.Take(snapshot, layout);
        if (!_powered)
            _smokes.Clear();
        var values = snapshot.PartVisuals;
        if (_visuals.Length != values.Length)
            _visuals = new float[values.Length];
        values.CopyTo(_visuals);
        var readings = snapshot.Readings;
        if (_readings.Length != readings.Length)
            _readings = new double[readings.Length];
        readings.CopyTo(_readings);
        var overloads = snapshot.Overloads;
        if (_overloads.Length != overloads.Length)
            _overloads = new float[overloads.Length];
        overloads.CopyTo(_overloads);
    }

    /// <summary>Draws the visuals taken last on a painter in the workbench's coordinates; nothing while switched off.</summary>
    /// <param name="workbench">The painter.</param>
    /// <param name="seconds">The time of the view's clock.</param>
    /// <param name="pixelsPerMil">How many pixels of the screen a thousandth of an inch takes.</param>
    public void Draw(IPainter workbench, double seconds = 0, double pixelsPerMil = 1)
    {
        if (!_powered)
            return;
        _redness.Draw(workbench);
        DrawSmokes(workbench, seconds, pixelsPerMil);
        foreach (var part in _layout.Parts)
        {
            var data = part.Part.Data;
            var count = data.VisualChannels.Count;
            var readingSize = data.Reading?.Size ?? 0;
            if ((count == 0 && readingSize == 0) || data.Drawing is not { } drawing || _failed.Contains(part.Part.Part.Id)
                || part.Part.VisualOffset + count > _visuals.Length || part.Part.ReadingOffset + readingSize > _readings.Length)
                continue;

            var values = new double[count];
            for (var c = 0; c < count; c++)
                values[c] = _visuals[part.Part.VisualOffset + c];
            var reading = new double[readingSize];
            Array.Copy(_readings, part.Part.ReadingOffset, reading, 0, readingSize);
            var elements = data.ElementCount;
            var overloads = new double[part.Part.ElementOffset + elements <= _overloads.Length ? elements : 0];
            for (var e = 0; e < overloads.Length; e++)
                overloads[e] = _overloads[part.Part.ElementOffset + e];
            if (!_states.TryGetValue(part.Part.Part.Id, out var states))
                _states[part.Part.Part.Id] = states = [];
            var painter = new PartPainter(
                workbench, part.Origin, part.Pins, part.Part.ControlValues, data.Grade(part.Part.Part.Grade), values, part.Orientation,
                reading, seconds, pixelsPerMil, states, overloads, part.Part.BurntElements);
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

    /// <summary>The smoke of the parts that burnt out, each by its drawing's own or by the view's; one that ran its time is forgotten.</summary>
    private void DrawSmokes(IPainter workbench, double seconds, double pixelsPerMil)
    {
        if (_smokes.Count == 0)
            return;
        foreach (var (id, started) in _smokes.ToArray())
        {
            var startedAt = started;
            if (double.IsNaN(startedAt))
                _smokes[id] = startedAt = seconds;
            var age = seconds - startedAt;
            if (_layout.Part(id) is not { } part || age >= BurnOutEffects.SmokeSeconds)
            {
                _smokes.Remove(id);
                continue;
            }

            var replaced = false;
            var data = part.Part.Data;
            if (data.Drawing is { } drawing && !_smokeFailed.Contains(id))
            {
                if (!_states.TryGetValue(id, out var states))
                    _states[id] = states = [];
                var painter = new PartPainter(
                    workbench, part.Origin, part.Pins, part.Part.ControlValues, data.Grade(part.Part.Part.Grade), null, part.Orientation,
                    null, seconds, pixelsPerMil, states, burntElements: part.Part.BurntElements);
                try
                {
                    replaced = drawing.DrawSmoke(painter, age);
                }
                catch (Exception exception)
                {
                    _smokeFailed.Add(id);
                    log.Write(new PartDrawingFailed(data.ModId, data.Id, id, exception));
                }
            }

            if (!replaced)
                BurnOutPainter.DrawSmoke(workbench, part.Bounds, age);
        }
    }
}
