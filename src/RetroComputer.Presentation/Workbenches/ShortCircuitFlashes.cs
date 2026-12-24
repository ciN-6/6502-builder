using RetroComputer.Game.Logic;
using RetroComputer.Modding;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// What the view shows of a short circuit, for every part with no code of its own: a red flash on each pin in conflict, both
/// sides of it, a rail's opposite included, and no text, no tooltip and no mark (ADR-0004: the game does not name the mistake). The
/// snapshot says which pins were in conflict since the one before (<see cref="Snapshot.PinConflicts"/>), so a conflict shorter than a
/// frame is flashed too. A flash lasts <see cref="FlashSeconds"/> of the view's clock from the last snapshot that told it, so it
/// lasts as long at 30 as at 144 frames a second, and nothing stays once the conflict is over and the flash has run out.
/// </summary>
public sealed class ShortCircuitFlashes
{
    private double _duration = FlashSeconds;

    /// <summary>How long a flash lasts, in seconds of the view's clock: a game value, long enough for a conflict of a microsecond to be seen.</summary>
    public const double FlashSeconds = 0.4;

    private static readonly PaintColor Red = new(0xE8, 0x1E, 0x1E);

    /// <summary>The flashes under way, by placed part and pin: the view's time of the last snapshot that told the pin in conflict.</summary>
    private readonly Dictionary<(int PlacedId, int Pin), double> _flashes = [];
    private readonly List<(int PlacedId, int Pin)> _over = [];
    private WorkbenchLayout _layout = WorkbenchLayout.Empty;

    /// <summary>How long a flash lasts, in seconds of the view's clock; <see cref="FlashSeconds"/> unless a test asks for another, such as a screenshot that outlasts the capture.</summary>
    public double Duration
    {
        get => _duration;
        set => _duration = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Whether a flash is under way: the layer is drawn again at each frame while it is.</summary>
    public bool IsAnimated => _flashes.Count > 0;

    /// <summary>Takes a snapshot's pins in conflict, at the time of the view's clock; switched off, it ends every flash.</summary>
    /// <param name="snapshot">The snapshot, kept no longer than this call.</param>
    /// <param name="layout">Where the parts' pins are on the workbench.</param>
    /// <param name="seconds">The time of the view's clock.</param>
    public void Take(Snapshot snapshot, WorkbenchLayout layout, double seconds)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _layout = layout;
        if (!snapshot.IsPowered)
        {
            _flashes.Clear();
            return;
        }

        var conflicts = snapshot.PinConflicts;
        if (conflicts.IndexOf(true) < 0)
            return;
        foreach (var part in snapshot.Topology.Parts)
        {
            for (var pin = 1; pin <= part.NetOfPin.Length; pin++)
            {
                if (part.PinOffset + pin - 1 < conflicts.Length && conflicts[part.PinOffset + pin - 1])
                    _flashes[(part.Part.Id, pin)] = seconds;
            }
        }
    }

    /// <summary>Draws the flashes under way on a painter in the workbench's coordinates, and forgets those that ran out.</summary>
    /// <param name="workbench">The painter.</param>
    /// <param name="seconds">The time of the view's clock.</param>
    public void Draw(IPainter workbench, double seconds)
    {
        if (_flashes.Count == 0)
            return;

        _over.Clear();
        foreach (var ((placedId, pin), flagged) in _flashes)
        {
            var age = Math.Max(0, seconds - flagged);
            if (age >= _duration)
            {
                _over.Add((placedId, pin));
                continue;
            }
            if (_layout.Part(placedId) is not { } part || pin > part.Pins.Count)
                continue;

            // Brightest at the start, fading out; a ring and a core, bigger than a pin so that it shows at any zoom.
            var fade = 1 - age / _duration;
            var at = part.Pins[pin - 1];
            workbench.Ellipse(at, 80, 80, Red.WithAlpha((byte)(0x90 * fade)), new PaintStroke(Red.WithAlpha((byte)(0xFF * fade)), 16));
            workbench.Ellipse(at, 34, 34, Red.WithAlpha((byte)(0xFF * fade)));
        }
        foreach (var gone in _over)
            _flashes.Remove(gone);
    }
}
