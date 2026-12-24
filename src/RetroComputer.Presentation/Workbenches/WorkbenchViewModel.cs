using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using RetroComputer.Simulation;

namespace RetroComputer.Presentation.Workbenches;

/// <summary>
/// The workbench on screen: what its build is, where the player looks at it from (zoom and pan), and the
/// gestures that place and remove parts and wires, each turned into a command. Ids of commands, parts and
/// wires are chosen here. The logic thread decides, and a refusal comes back as a <see cref="Rejected"/>
/// event shown briefly; only the placement preview looks ahead, to show what would be refused.
/// </summary>
/// <remarks>
/// Points on the workbench are in thousandths of an inch; points of the viewport, the control showing it,
/// in device-independent pixels, the workbench's origin at (<see cref="PanX"/>, <see cref="PanY"/>) and
/// <see cref="PixelsPerMil"/> × <see cref="Zoom"/> pixels to a thousandth of an inch.
/// </remarks>
public sealed partial class WorkbenchViewModel : ObservableObject
{
    /// <summary>Pixels to a thousandth of an inch at zoom 1: an 830-point breadboard is about 650 pixels wide.</summary>
    public const double PixelsPerMil = 0.1;

    public const double MinimumZoom = 0.25;
    public const double MaximumZoom = 4;
    private const double ZoomStep = 1.25;

    /// <summary>Where the workbench's origin sits in the viewport until the player moves it.</summary>
    private const double HomePan = 24;

    private readonly ViewChannels _channels;
    private readonly PartRegistry _parts;
    private readonly Action<Message> _refused;
    private readonly Action<TechUnlocked>? _techUnlocked;
    private int _nextPlacedId = 1;

    /// <summary>The push-button held down by the pointer, released when the pointer lets go.</summary>
    private LaidControl? _held;
    private KnobGesture? _knob;

    /// <summary>Where the first lead or end of the part in hand is planted, once it is.</summary>
    private (CircuitPoint Point, PaintPoint At)? _firstEnd;

    /// <summary>For a cable in hand, the row of plugs of its first end once planted; <see cref="_firstEnd"/> is its plug 1.</summary>
    private CableRow? _firstRow;

    /// <summary>Where the hand is over the workbench, or <see langword="null"/> while the pointer is elsewhere.</summary>
    private PaintPoint? _handAt;

    /// <summary>The message shown when <c>R</c> finds no orientation the part selected fits in.</summary>
    public const string CannotTurnKey = "core.ui.workbench.cannot-turn";

    /// <summary>How close to a Bend of the wire selected the pointer must be to take it, in thousandths of an inch.</summary>
    public const double BendReachMils = 45;

    /// <summary>The wire selected being bent, while it is.</summary>
    private BendGesture? _bend;

    /// <summary>The part placed being moved, while it is.</summary>
    private MoveGesture? _move;

    /// <summary>The cable's end being moved, while it is.</summary>
    private EndGesture? _end;

    /// <summary>The probe's end held, while it is.</summary>
    private ProbeGesture? _probe;
    private long _topologyVersion = -1;
    private Topology _topology = null!;
    private PaintPoint? _tracedAt;
    private double _viewportWidth;
    private double _viewportHeight;

    /// <param name="channels">The three channels to the logic thread; commands are numbered with the other view models' if they are <see cref="ViewChannels"/>.</param>
    /// <param name="parts">The parts the game knows, to read their data.</param>
    /// <param name="localizer">Translates the Inventory's names.</param>
    /// <param name="refused">Shows the reason a command was refused.</param>
    /// <param name="log">The view's log; a new one unless given.</param>
    /// <param name="techUnlocked">Announces a tech unlocked; nothing unless given.</param>
    public WorkbenchViewModel(
        ILogicChannels channels, PartRegistry parts, Localizer localizer, Action<Message> refused, ViewLog? log = null,
        Action<TechUnlocked>? techUnlocked = null)
    {
        _channels = ViewChannels.Of(channels);
        _parts = parts;
        _refused = refused;
        _techUnlocked = techUnlocked;
        Log = log ?? new ViewLog();
        Inventory = new InventoryViewModel(parts, localizer);
        Inventory.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(InventoryViewModel.InHand))
                return;
            _firstEnd = null;
            _firstRow = null;
            // An empty hand forgets which way the part was turned.
            if (Inventory.InHand is null)
                HandOrientation = Orientation.None;
            RefreshPreview();
            RefreshNetTrace();
        };
    }

    /// <summary>The Inventory panel, which follows the same snapshots.</summary>
    public InventoryViewModel Inventory { get; }

    /// <summary>The view's log, where a part's drawing that throws is written.</summary>
    public ViewLog Log { get; }

    /// <summary>Where everything of the build lies, as of the last snapshot.</summary>
    [ObservableProperty]
    public partial WorkbenchLayout Layout { get; private set; } = WorkbenchLayout.Empty;

    /// <summary>The part or wire selected by a click, which Delete removes.</summary>
    [ObservableProperty]
    public partial WorkbenchItem? Selected { get; private set; }

    /// <summary>The Bends of the wire selected, as the player sees them while bending it; none when no wire is selected.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<BendHandle> SelectedBends { get; private set; } = [];

    /// <summary>The part in hand where it would land, while the pointer is over the workbench.</summary>
    [ObservableProperty]
    public partial PlacementPreview? Preview { get; private set; }

    /// <summary>Which way the part in hand is turned; back to none when the hand empties.</summary>
    [ObservableProperty]
    public partial Orientation HandOrientation { get; private set; }

    /// <summary>How close the player looks: 1 at the start.</summary>
    [ObservableProperty]
    public partial double Zoom { get; private set; } = 1;

    /// <summary>Where the workbench's origin is in the viewport, in pixels, across.</summary>
    [ObservableProperty]
    public partial double PanX { get; private set; } = HomePan;

    /// <summary>Where the workbench's origin is in the viewport, in pixels, down.</summary>
    [ObservableProperty]
    public partial double PanY { get; private set; } = HomePan;

    /// <summary>What a reference hovered in an explanation points at, if any: a part, or one of its pins.</summary>
    [ObservableProperty]
    public partial ReferenceTarget? Highlighted { get; private set; }

    /// <summary>Where <see cref="Highlighted"/> lies in the build: every placed part of its kind, or that pin of each.</summary>
    [ObservableProperty]
    public partial WorkbenchHighlights Highlights { get; private set; } = WorkbenchHighlights.None;

    /// <summary>The commands sent so far, the last one last.</summary>
    public long LastCommandId => _channels.LastCommandId;

    // ---- The frame loop's side: events in, snapshots in, a snapshot asked for. ----

    /// <summary>Takes every event waiting, in order.</summary>
    public void TakeEvents()
    {
        while (_channels.TryTakeEvent(out var gameEvent))
            OnEvent(gameEvent);
    }

    /// <summary>A part burnt out just now, for the view to show its smoke; a build opened with burnt parts raises nothing.</summary>
    public event EventHandler<PartBurntOut>? BurntOut;

    /// <summary>Takes the latest snapshot, if one arrived, and follows it; it is the caller's until the next call.</summary>
    public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot)
    {
        if (!_channels.TryTakeSnapshot(out snapshot))
            return false;
        OnSnapshot(snapshot);
        return true;
    }

    /// <summary>Asks for the next snapshot, once a frame.</summary>
    public void RequestSnapshot() => _channels.RequestSnapshot();

    /// <summary>Follows a snapshot: the build when its topology changed, the Inventory when the career's summary did.</summary>
    public void OnSnapshot(Snapshot snapshot)
    {
        Inventory.Update(snapshot.Career);
        var topology = snapshot.Topology;
        if (topology.Version == _topologyVersion)
            return;

        _topologyVersion = topology.Version;
        foreach (var part in topology.Parts)
            _nextPlacedId = Math.Max(_nextPlacedId, part.Part.Id + 1);
        foreach (var wire in topology.Wires)
            _nextPlacedId = Math.Max(_nextPlacedId, wire.Wire.Id + 1);
        _topology = topology;
        Layout = WorkbenchLayout.Of(topology);
        Highlights = CurrentHighlights();
        if (Selected is { } selected && !Exists(selected))
            Selected = null;
        if (Renaming is { } renaming && Layout.Part(renaming.PlacedId) is null)
            Renaming = null;
        if (_firstEnd is { } first && Layout.PointOf(first.Point) is null)
        {
            _firstEnd = null;
            _firstRow = null;
        }
        if (_move is { } move)
            _move = Layout.Part(move.Part.Part.Part.Id) is { } part ? move with { Part = part } : null;
        if (_bend is { } bend)
            _bend = Layout.Wires.FirstOrDefault(wire => wire.Wire.Wire.Id == bend.Wire.Wire.Wire.Id) is { } wire ? bend with { Wire = wire } : null;
        if (_end is { } end)
            _end = Layout.Wires.FirstOrDefault(wire => wire.Wire.Wire.Id == end.Wire.Wire.Wire.Id) is { } cable ? end with { Wire = cable } : null;
        if (_probe is { } probe)
            _probe = Layout.Part(probe.Part.Part.Part.Id) is { } held ? probe with { Part = held } : null;
        RefreshPreview();
        RefreshNetTrace();
    }

    /// <summary>An event of the logic thread: a refused command shows its reason, translated; a tech unlocked is announced.</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case Rejected rejected:
                _refused(PartCalled.Of(rejected.MessageKey, rejected.Arguments));
                break;
            case TechUnlocked unlocked:
                _techUnlocked?.Invoke(unlocked);
                break;
            case PartBurntOut burntOut:
                BurntOut?.Invoke(this, burntOut);
                break;
        }
    }

    /// <summary>
    /// A reference of an explanation hovered, or left: highlights the part or the pin it points at on the
    /// workbench, on every copy placed, and the part's line in the Inventory.
    /// </summary>
    public void Highlight(ReferenceTarget? target)
    {
        Highlighted = target;
        Highlights = CurrentHighlights();
        Inventory.Highlight(target?.PartId);
    }

    private int? _highlightedPlacedId;

    /// <summary>
    /// A section of the Control panel pointed at, or left: highlights that one placed part on the workbench, the same
    /// way a reference of an explanation does. <see langword="null"/> leaves none.
    /// </summary>
    public void HighlightPlaced(int? placedId)
    {
        _highlightedPlacedId = placedId;
        Highlights = CurrentHighlights();
    }

    private WorkbenchHighlights CurrentHighlights()
    {
        var reference = HighlightsOf(Highlighted);
        if (_highlightedPlacedId is not { } placedId || Layout.Part(placedId) is not { } part)
            return reference;
        return new WorkbenchHighlights([.. reference.Parts, part.Bounds], reference.Pins, reference.Labels);
    }

    private WorkbenchHighlights HighlightsOf(ReferenceTarget? target)
    {
        if (target is null)
            return WorkbenchHighlights.None;

        var parts = new List<PaintRectangle>();
        var pins = new List<PaintPoint>();
        var labels = new List<PinTag>();
        foreach (var part in Layout.Parts)
        {
            if (part.Part.Part.PartId != target.PartId)
                continue;
            if (target.Pin is not { } pin)
                parts.Add(part.Bounds);
            else if (pin >= 1 && pin <= part.Pins.Count)
            {
                pins.Add(part.Pins[pin - 1]);
                labels.Add(new PinTag(part.Pins[pin - 1], part.Part.Data.Pins[pin - 1].Name));
            }
        }

        return new WorkbenchHighlights(parts, pins, labels);
    }

    // ---- The Net trace. ----

    /// <summary>The Net under the pointer while Alt is held; empty when the mode is off. Never part of the build, never an Undo step.</summary>
    [ObservableProperty]
    public partial WorkbenchNetTrace NetTrace { get; private set; } = WorkbenchNetTrace.None;

    /// <summary>
    /// The Net trace's point: where the pointer is while Alt is held, or <see langword="null"/> when Alt is not held or the
    /// pointer is away. The trace is empty with a part in hand and during a gesture, and follows the build when it changes.
    /// </summary>
    public void TraceNetAt(PaintPoint? at)
    {
        _tracedAt = at;
        RefreshNetTrace();
    }

    private void RefreshNetTrace()
    {
        var trace = _tracedAt is { } at && Inventory.InHand is null && !IsGestureUnderway ? NetTraceAt(at) : WorkbenchNetTrace.None;
        if (!trace.IsEmpty || !NetTrace.IsEmpty)
            NetTrace = trace;
    }

    /// <summary>The wire, hole or pin at a point gives its net; a wire first, as it is drawn over the holes. No net, or a body, gives nothing.</summary>
    private WorkbenchNetTrace NetTraceAt(PaintPoint at)
    {
        if (_topology is null)
            return WorkbenchNetTrace.None;

        var net = -1;
        for (var i = Layout.Wires.Count - 1; i >= 0 && net < 0; i--)
        {
            // A cable's conductors share one curve, so its body gives no net; the plugs' holes and pins do.
            if (Layout.Wires[i].Conductors == 1 && Layout.Wires[i].Curve.DistanceTo(at) <= WorkbenchLayout.WireReachMils)
            {
                net = Layout.Wires[i].Wire.Net;
                if (net < 0)
                    return WorkbenchNetTrace.None;
            }
        }

        if (net < 0 && Layout.ConnectionAt(at) is { } connection)
            net = _topology.NetOf(connection.Point);
        if (net < 0)
            return WorkbenchNetTrace.None;

        var nets = NetsJoinedTo(net);
        var wires = new List<IReadOnlyList<PaintPoint>>();
        foreach (var wire in Layout.Wires)
        {
            if (wire.Wire.Nets.Any(nets.Contains))
                wires.Add([.. wire.Curve.Samples.Select(sample => sample.At)]);
        }

        var holes = new List<PaintPoint>();
        foreach (var hole in Layout.Holes)
        {
            if (nets.Contains(_topology.NetOf(CircuitPoint.AtHole(hole.HolderId, hole.Name))))
                holes.Add(hole.At);
        }

        var pins = new List<NetTracePin>();
        foreach (var part in Layout.Parts)
        {
            for (var pin = 0; pin < part.Pins.Count && pin < part.Part.NetOfPin.Length; pin++)
            {
                if (!nets.Contains(part.Part.NetOfPin[pin]))
                    continue;
                // A pin known by its number alone (a resistor's) has no name worth showing.
                var name = part.Part.Data.Pins[pin].Name;
                pins.Add(new NetTracePin(part.Pins[pin], name == part.Part.Data.Pins[pin].Number.ToString() ? "" : name));
            }
        }

        return new WorkbenchNetTrace(wires, holes, pins);
    }

    /// <summary>The net and every net a contact closed now joins to it, such as a pressed push-button's: resistors join nothing.</summary>
    private HashSet<int> NetsJoinedTo(int net)
    {
        var nets = new HashSet<int> { net };
        bool grew;
        do
        {
            grew = false;
            foreach (var part in _topology.Parts)
            {
                foreach (var contact in part.Data.Contacts)
                {
                    if (contact.ControlId is not { } control)
                        continue;
                    var index = part.Data.ControlIndex(control);
                    if (index >= part.ControlValues.Length || part.ControlValues[index] == 0)
                        continue;
                    if (!contact.Pins.Any(pin => nets.Contains(part.NetOfPin[pin - 1])))
                        continue;
                    foreach (var pin in contact.Pins)
                        grew |= part.NetOfPin[pin - 1] >= 0 && nets.Add(part.NetOfPin[pin - 1]);
                }
            }
        }
        while (grew);
        return nets;
    }

    // ---- The hand. ----

    /// <summary>Whether the first lead or end of the part in hand is planted, the second one following the pointer.</summary>
    public bool IsFirstEndPlanted => _firstEnd is not null;

    /// <summary>The pointer moved over the workbench, to <paramref name="at"/>, or left it: the preview follows.</summary>
    public void PointHandAt(PaintPoint? at)
    {
        _handAt = at;
        RefreshPreview();
    }

    /// <summary>
    /// A click on the workbench with a part in hand: places it where its preview shows it. A part with two leads
    /// or a wire takes a click for each end; away from holes, such a click does nothing. A part that cannot go
    /// there stays in hand, and the reason is shown.
    /// </summary>
    /// <param name="at">Where the pointer is.</param>
    /// <param name="another">Whether the hand then takes another copy, while there is one, instead of being empty.</param>
    public void PlaceInHand(PaintPoint at, bool another = false)
    {
        PointHandAt(at);
        if (Inventory.InHand is not { Data: { } data } item || Preview is not { } preview)
            return;

        if (item.Gesture == PartGesture.Whole)
        {
            DropPart(data.Id, at, HandOrientation, item.Grade);
        }
        else
        {
            var row = IsCable(data) ? RowAt(data, at, HandOrientation) : null;
            if ((row?.Plugs[0] ?? EndAt(data, at)) is not { } end)
                return;
            if (_firstEnd is not { } first)
            {
                if (preview.IsBlocked)
                    _refused(row?.Fault is { } fault ? new Message(fault) : new Message(RejectionKeys.HoleOccupied, MessageArgument.Raw("hole", end.Point.Hole ?? "")));
                else
                {
                    _firstEnd = end;
                    _firstRow = row;
                }

                RefreshPreview();
                return;
            }

            if (row is not null && _firstRow is not null)
                Send(id => new AddWire(id, NextPlacedId(), data.Id, GradeOf(data), _firstRow.End, row.End));
            else
                SendFromEndToEnd(data, first, end);
        }

        // A part refused stays in hand.
        if (preview.IsBlocked)
            return;
        if (another)
        {
            _firstEnd = null;
            _firstRow = null;
        }
        else
            Inventory.EmptyHand();
        RefreshPreview();
    }

    private void RefreshPreview()
    {
        var preview = PreviewOfEnd() ?? PreviewOfBend() ?? PreviewOfMove() ?? PreviewInHand();
        if (preview is null || !preview.LooksLike(Preview))
            Preview = preview;
        IReadOnlyList<BendHandle> bends = _bend is { } bend ? bend.Shown : SelectedWire()?.Bends ?? [];
        if (!bends.SequenceEqual(SelectedBends))
            SelectedBends = bends;
    }

    private PlacementPreview? PreviewInHand()
    {
        if (_handAt is not { } at || Inventory.InHand is not { Data: { } data } item)
            return null;
        if (IsCable(data))
            return PreviewCable(data, at);
        return item.Gesture == PartGesture.Whole ? PreviewWhole(data, at) : PreviewEnds(data, at);
    }

    private PlacementPreview PreviewWhole(PartData data, PaintPoint at)
    {
        var orientation = HandOrientation;
        var (position, planted) = PlaceOf(data, at, orientation, GradeOf(data));
        var origin = new PaintPoint(position.XMils, position.YMils);
        var pins = PackageGeometry.PinOffsets(data);
        for (var i = 0; i < pins.Length; i++)
            pins[i] = origin + orientation.Rotate(pins[i]);
        var taken = (planted ?? []).Where(pin => Layout.IsTaken(pin.HolderId, pin.Hole)).Select(pin => pins[pin.Pin - 1]).ToList();
        return NewPreview(data, origin, pins, [.. (planted ?? []).Select(pin => pins[pin.Pin - 1])], taken, taken.Count > 0) with
        {
            Orientation = orientation,
        };
    }

    private PlacementPreview PreviewEnds(PartData data, PaintPoint at)
    {
        var here = EndAt(data, at);
        var tip = here?.At ?? at;
        var holes = new List<PaintPoint>();
        var taken = new List<PaintPoint>();
        if (_firstEnd is { Point.Hole: not null } planted)
            holes.Add(planted.At);
        if (here is { Point: { Hole: { } hole } point })
        {
            holes.Add(tip);
            if (Layout.IsTaken(point.PartId, hole) || point == _firstEnd?.Point)
                taken.Add(tip);
        }

        if (_firstEnd is not { } first)
            return NewPreview(data, tip, [tip, tip + new PaintPoint(PackageGeometry.UnplantedLeadSpan, 0)], holes, taken, taken.Count > 0);

        var (dx, dy) = (tip.X - first.At.X, tip.Y - first.At.Y);
        var tooFar = data.Package is TwoLeadPackage { MaxSpan: { } span } && Math.Sqrt(dx * dx + dy * dy) > span * Package.PinPitchMils;
        return NewPreview(data, first.At, [first.At, tip], holes, taken, tooFar || taken.Count > 0 || here?.Point == first.Point);
    }

    private static bool IsCable(PartData? data) => data?.Package is WirePackage { Conductors: > 1 };

    /// <summary>
    /// The row of plugs an end of <paramref name="data"/> would have with its plug 1 near <paramref name="at"/>, turned
    /// to <paramref name="orientation"/>: plug 1 where a wire's end would go, the others one pitch on from it each,
    /// as far as there is a hole or a pin to take them.
    /// </summary>
    private CableRow? RowAt(PartData data, PaintPoint at, Orientation orientation)
    {
        if (EndAt(data, at) is not { } first)
            return null;
        var wanted = ((WirePackage)data.Package).Conductors;
        var step = orientation.Rotate(new PaintPoint(Package.PinPitchMils, 0));
        List<(CircuitPoint Point, PaintPoint At)> plugs = [first];
        for (var k = 1; k < wanted; k++)
        {
            if (ConnectionExactlyAt(new PaintPoint(first.At.X + k * step.X, first.At.Y + k * step.Y)) is not { } plug)
                break;
            plugs.Add(plug);
        }

        return new CableRow(plugs, wanted, orientation);
    }

    /// <summary>The hole or free pin at <paramref name="target"/>, to the mil, if any.</summary>
    private (CircuitPoint Point, PaintPoint At)? ConnectionExactlyAt(PaintPoint target) =>
        Layout.ConnectionAt(target) is { } plug && Math.Abs(plug.At.X - target.X) <= 1 && Math.Abs(plug.At.Y - target.Y) <= 1 ? plug : null;

    private PlacementPreview PreviewCable(PartData data, PaintPoint at)
    {
        var row = RowAt(data, at, HandOrientation);
        var tip = row?.Plugs[0].At ?? at;
        var plugs = row?.Plugs.Select(plug => plug.At).ToList() ?? [];
        var holes = new List<PaintPoint>();
        var taken = new List<PaintPoint>();
        foreach (var (point, where) in row?.Plugs ?? [])
        {
            if (point.Hole is not { } hole)
                continue;
            holes.Add(where);
            if (Layout.IsTaken(point.PartId, hole) || (_firstRow?.Plugs.Any(plug => plug.Point == point) ?? false))
                taken.Add(where);
        }

        var blocked = taken.Count > 0 || row?.Fault is not null;
        if (_firstRow is not { } first)
        {
            var stub = new[] { tip, tip + new PaintPoint(PackageGeometry.UnplantedLeadSpan, 0) };
            return NewPreview(data, tip, stub, holes, taken, blocked) with { FirstPlugs = plugs, Orientation = HandOrientation };
        }

        var firstPlugs = first.Plugs.Select(plug => plug.At).ToList();
        holes.InsertRange(0, first.Plugs.Where(plug => plug.Point.Hole is not null).Select(plug => plug.At));
        return NewPreview(data, first.Plugs[0].At, [first.Plugs[0].At, tip], holes, taken, blocked || row is null)
            with { FirstPlugs = firstPlugs, LastPlugs = plugs, Orientation = HandOrientation };
    }

    private sealed record CableRow(IReadOnlyList<(CircuitPoint Point, PaintPoint At)> Plugs, int Wanted, Orientation Orientation)
    {
        public WireEnd End => new([.. Plugs.Select(plug => plug.Point)], Orientation);

        /// <summary>Why the row is no end of the cable, or <see langword="null"/> if it is one.</summary>
        public string? Fault
        {
            get
            {
                if (Plugs.Any(plug => plug.Point.PartId != Plugs[0].Point.PartId) || Plugs.Any(plug => (plug.Point.Hole is null) != (Plugs[0].Point.Hole is null)))
                    return RejectionKeys.CableEndMixed;
                return Plugs.Count == Wanted ? null : RejectionKeys.CableEndNotARow;
            }
        }
    }

    private PlacementPreview NewPreview(
        PartData data, PaintPoint origin, IReadOnlyList<PaintPoint> pins, IReadOnlyList<PaintPoint> holes,
        IReadOnlyList<PaintPoint> taken, bool isBlocked) =>
        new(data, data.Grade(GradeOf(data)), _nextPlacedId, origin, pins, holes, taken, isBlocked);

    /// <summary>Where an end of the part goes near <paramref name="at"/>: a hole, or a free pin too for a wire.</summary>
    private (CircuitPoint Point, PaintPoint At)? EndAt(PartData data, PaintPoint at) =>
        Layout.ConnectionAt(at) is { } end && (end.Point.Hole is not null || data.Package is WirePackage) ? end : null;

    private void SendFromEndToEnd(PartData data, (CircuitPoint Point, PaintPoint At) from, (CircuitPoint Point, PaintPoint At) to)
    {
        if (data.Package is WirePackage)
        {
            Send(id => new AddWire(id, NextPlacedId(), data.Id, GradeOf(data), from.Point, to.Point));
            return;
        }

        var position = new WorkbenchPoint((int)Math.Round(from.At.X), (int)Math.Round(from.At.Y));
        Send(id => new PlacePart(id, NextPlacedId(), data.Id, GradeOf(data), position,
            [new PlantedPin(1, from.Point.PartId, from.Point.Hole!), new PlantedPin(2, to.Point.PartId, to.Point.Hole!)]));
    }

    // ---- Gestures. ----

    /// <summary>
    /// Places a part at <paramref name="at"/>, where the pointer holds it by the middle of its body. A DIP snaps to holes, straddling a breadboard's groove with pin 1 bottom
    /// left; a module dropped near holes plugs its connector into them, each pin on its own strip; any other
    /// part, or one dropped away from holes, lies on the workbench, on the pin pitch's grid.
    /// </summary>
    /// <param name="partId">The part's id.</param>
    /// <param name="at">Where the pointer holds it.</param>
    /// <param name="orientation">Which way it is turned, around the middle of its body.</param>
    /// <param name="grade">The grade of the copy placed; none for the grade of the part's first line in the Inventory.</param>
    public void DropPart(string partId, PaintPoint at, Orientation orientation = Orientation.None, string? grade = null)
    {
        if (!_parts.TryGet(partId, out var part))
            return;

        var (position, planted) = PlaceOf(part.Data, at, orientation, grade ?? GradeOf(part.Data));
        Send(id => new PlacePart(id, NextPlacedId(), partId, grade ?? GradeOf(part.Data), position, planted, orientation));
    }

    /// <summary>
    /// Where a part held by the middle of its body, turned to <paramref name="orientation"/>, goes: its position, and the
    /// holes its pins are planted in if any.
    /// </summary>
    private (WorkbenchPoint Position, IReadOnlyList<PlantedPin>? PlantedPins) PlaceOf(PartData data, PaintPoint at, Orientation orientation, string? grade)
    {
        var body = PackageGeometry.Body(data, PackageGeometry.PinOffsets(data), grade);
        var origin = at - orientation.Rotate(body.Centre);
        if (data.Package is DipPackage or ModulePackage or PinPatternPackage && Layout.SnapPins(data, origin, orientation) is { } placement)
            return (placement.Position, placement.PlantedPins);
        return (new WorkbenchPoint(OnGrid(origin.X), OnGrid(origin.Y)), null);
    }

    /// <summary>
    /// A drag from one hole to another with the hand empty: draws a wire, the first left in the Inventory. A drag
    /// that does not start and end on a hole or a free pin does nothing.
    /// </summary>
    public void ConnectHoles(PaintPoint from, PaintPoint to)
    {
        if (Layout.ConnectionAt(from) is not { } start || Layout.ConnectionAt(to) is not { } end)
            return;

        if (Inventory.FirstWire?.Data is { } wire)
            SendFromEndToEnd(wire, start, end);
    }

    // ---- Bending the wire selected. ----

    /// <summary>Whether the wire selected is being bent: a Bend dragged, its curve following the pointer.</summary>
    public bool IsBending => _bend is not null;

    /// <summary>
    /// The pointer pressed on the wire selected, with the hand empty: takes the Bend under it, or the wire itself, to add a
    /// Bend there once dragged. A wire not selected does not bend, so that the holes under it still draw wires. Controls come
    /// first: the caller asks <see cref="PressControl"/> before.
    /// </summary>
    /// <returns>Whether the wire selected was taken; otherwise the press is another gesture.</returns>
    public bool GrabWire(PaintPoint at)
    {
        _bend = null;
        if (SelectedWire() is not { } wire)
            return false;

        var bends = wire.Bends.ToList();
        if (BendAt(bends, at) is { } taken)
        {
            _bend = new BendGesture(wire, bends, taken, IsNew: false);
            return true;
        }

        if (wire.Curve.DistanceTo(at) > WorkbenchLayout.WireReachMils)
            return false;
        _bend = new BendGesture(wire, bends, wire.Curve.SegmentNearest(at), IsNew: true);
        return true;
    }

    /// <summary>The Bend taken follows the pointer to <paramref name="at"/>, to the mil, and the wire's curve with it.</summary>
    public void DragBendTo(PaintPoint at)
    {
        if (_bend is not { } bend)
            return;
        var point = new PaintPoint(Math.Round(at.X), Math.Round(at.Y));
        var bends = bend.Bends.ToList();
        if (bend.IsNew && !bend.Dragged)
            bends.Insert(bend.Index, new BendHandle(point, Corner: false));
        else
            bends[bend.Index] = bends[bend.Index] with { At = point };
        _bend = bend with { Bends = bends, Joined = JoinedWithNeighbour(bends, bend.Index), Dragged = true };
        RefreshPreview();
    }

    /// <summary>The Bend let go: one <see cref="BendWire"/> with all the wire's Bends, or nothing when they did not change.</summary>
    public void DropBend()
    {
        if (_bend is not { } bend)
            return;
        _bend = null;
        RefreshPreview();
        if (!bend.Dragged)
            return;
        SendBends(bend.Wire, bend.Shown);
    }

    /// <summary>
    /// A double click on the wire selected: on its soft Bend, makes it a Corner; on a Corner, a soft Bend again, one point
    /// either way; elsewhere on the wire, adds a Corner there, in its place along the wire. One <see cref="BendWire"/> each.
    /// A wire not selected takes nothing, nor does the end of a wire of one conductor: a Corner there could not be dragged,
    /// the end being taken first.
    /// </summary>
    /// <returns>Whether the wire selected was there; otherwise the double click is another gesture.</returns>
    public bool DoubleClickAt(PaintPoint at)
    {
        _bend = null;
        RefreshPreview();
        if (SelectedWire() is not { } wire)
            return false;

        var bends = wire.Bends.ToList();
        if (BendAt(bends, at) is { } i)
            bends[i] = bends[i] with { Corner = !bends[i].Corner };
        else if (wire.Curve.DistanceTo(at) <= WorkbenchLayout.WireReachMils && !(wire.Conductors == 1 && EndUnder(wire, at, pins: true) is not null))
            bends.Insert(wire.Curve.SegmentNearest(at), new BendHandle(new PaintPoint(Math.Round(at.X), Math.Round(at.Y)), Corner: true));
        else
            return false;
        SendBends(wire, bends);
        return true;
    }

    /// <summary>Escape while a Bend is dragged: the wire stays as it was, and nothing is sent.</summary>
    public void CancelBend()
    {
        if (_bend is null)
            return;
        _bend = null;
        RefreshPreview();
    }

    /// <summary>Shift and a right click: on a Bend of the wire selected, removes that Bend and keeps the wire.</summary>
    /// <returns>Whether a Bend was there; otherwise the Shift and right click removes what is under the pointer.</returns>
    public bool RemoveBendAt(PaintPoint at)
    {
        if (SelectedWire() is not { } wire)
            return false;
        var bends = wire.Bends.ToList();
        if (BendAt(bends, at) is not { } i)
            return false;
        bends.RemoveAt(i);
        SendBends(wire, bends);
        return true;
    }

    /// <summary>Whether a Bend of the wire selected is within reach of <paramref name="at"/>.</summary>
    public bool IsBendAt(PaintPoint at) => SelectedWire() is { } wire && BendAt(wire.Bends.ToList(), at) is not null;

    /// <summary>The Bend within reach of <paramref name="at"/>, the first along the wire.</summary>
    private static int? BendAt(IReadOnlyList<BendHandle> bends, PaintPoint at)
    {
        for (var i = 0; i < bends.Count; i++)
        {
            if (Distance(bends[i].At, at) <= BendReachMils)
                return i;
        }
        return null;
    }

    /// <summary>
    /// The Bends as they would be if the one at <paramref name="index"/> were let go now: when it lies within reach of its
    /// direct neighbour Bend, both become one Corner, on the neighbour, which does not move; otherwise none.
    /// </summary>
    private static IReadOnlyList<BendHandle>? JoinedWithNeighbour(IReadOnlyList<BendHandle> bends, int index)
    {
        int? nearest = null;
        foreach (var neighbour in new[] { index - 1, index + 1 })
        {
            if (neighbour < 0 || neighbour >= bends.Count)
                continue;
            var distance = Distance(bends[neighbour].At, bends[index].At);
            if (distance <= BendReachMils && (nearest is null || distance < Distance(bends[nearest.Value].At, bends[index].At)))
                nearest = neighbour;
        }

        if (nearest is not { } joined)
            return null;
        var result = bends.ToList();
        result[joined] = result[joined] with { Corner = true };
        result.RemoveAt(index);
        return result;
    }

    private void SendBends(LaidWire wire, IReadOnlyList<BendHandle> bends)
    {
        var points = bends.Select(bend => new WorkbenchPoint((int)Math.Round(bend.At.X), (int)Math.Round(bend.At.Y), bend.Corner)).ToList();
        if (points.SequenceEqual(wire.Wire.Wire.Bends))
            return;
        Send(id => new BendWire(id, wire.Wire.Wire.Id, points));
    }

    partial void OnSelectedChanged(WorkbenchItem? value) => RefreshPreview();

    private LaidWire? SelectedWire() =>
        Selected is { IsWire: true } selected ? Layout.Wires.FirstOrDefault(wire => wire.Wire.Wire.Id == selected.PlacedId) : null;

    private PlacementPreview? PreviewOfBend()
    {
        if (_bend is not { Dragged: true } bend || !_parts.TryGet(bend.Wire.Wire.Wire.PartId, out var part))
            return null;
        List<PaintPoint> path = [bend.Wire.Path[0], .. bend.Shown.Select(shown => shown.At), bend.Wire.Path[^1]];
        List<bool> corners = [false, .. bend.Shown.Select(shown => shown.Corner), false];
        return new PlacementPreview(part.Data, null, bend.Wire.Wire.Wire.Id, path[0], path, [], [], IsBlocked: false,
            FirstPlugs: bend.Wire.FromPlugs, LastPlugs: bend.Wire.ToPlugs, Corners: corners);
    }

    private static double Distance(PaintPoint a, PaintPoint b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>
    /// The wire selected being bent: its Bends as they are now, the one taken, whether it is a new one, and the Bends once
    /// the one taken is joined with a neighbour, while it is within reach of it.
    /// </summary>
    private sealed record BendGesture(
        LaidWire Wire, IReadOnlyList<BendHandle> Bends, int Index, bool IsNew, bool Dragged = false, IReadOnlyList<BendHandle>? Joined = null)
    {
        /// <summary>The Bends to draw, and to send when it is let go.</summary>
        public IReadOnlyList<BendHandle> Shown => Joined ?? Bends;
    }

    // ---- Moving a part placed. ----

    /// <summary>Whether a part placed is being moved: grabbed by its body, its preview following the pointer.</summary>
    public bool IsMoving => _move is not null;

    /// <summary>
    /// The pointer pressed on the workbench with the hand empty: grabs the part whose body is under it, to move it. The
    /// body is whatever is neither a hole nor a pin planted nowhere: a breadboard is held by its edges and its groove. A
    /// programmable chip is held by its whole body, the holes it covers included, so that it can go to the programmer.
    /// Controls come first: the caller asks <see cref="PressControl"/> before.
    /// </summary>
    /// <returns>Whether a part was grabbed; otherwise the press may draw a wire.</returns>
    public bool GrabPart(PaintPoint at)
    {
        _move = null;
        if (Layout.PartAt(at) is not { } part)
            return false;
        if (part.Part.Data.Content is null && Layout.ConnectionAt(at) is not null)
            return false;
        _move = new MoveGesture(part, at, at);
        return true;
    }

    /// <summary>
    /// A part placed grabbed from outside the workbench, by its middle, such as the chip in a socket of the Control panel: from
    /// here it follows the pointer, is previewed and dropped like any part grabbed by its body.
    /// </summary>
    /// <returns>Whether the part is placed.</returns>
    public bool GrabPlaced(int placedId)
    {
        _move = null;
        if (Layout.Part(placedId) is not { } part)
            return false;
        var middle = part.Bounds.Centre;
        _move = new MoveGesture(part, middle, middle);
        return true;
    }

    /// <summary>The part grabbed is over something that is not the workbench: nothing is previewed, and it still waits to be let go or cancelled.</summary>
    public void ParkGrabbed()
    {
        if (_move is not { } move)
            return;
        _move = move with { At = move.From, Dragged = false };
        RefreshPreview();
    }

    /// <summary>
    /// The part grabbed let go over the socket of the placed part <paramref name="programmerId"/> in the Control panel: one
    /// <see cref="MoveChipToProgrammer"/>. Nothing is sent when it is already in that socket; the logic thread refuses a part
    /// that is not programmable, that does not fit or a socket that is taken, and the part stays where it was.
    /// </summary>
    public void DropGrabbedOnSocket(int programmerId)
    {
        if (_move is not { } move)
            return;
        _move = null;
        RefreshPreview();
        var placed = move.Part.Part.Part;
        if (placed.Socket != programmerId)
            Send(id => new MoveChipToProgrammer(id, placed.Id, programmerId));
    }

    /// <summary>The part grabbed follows the pointer to <paramref name="at"/>: the placement preview shows where it would land.</summary>
    public void MoveGrabbedTo(PaintPoint at)
    {
        if (_move is not { } move)
            return;
        _move = move with { At = at, Dragged = true };
        RefreshPreview();
    }

    /// <summary>
    /// The part grabbed let go at <paramref name="at"/>: one <see cref="MovePart"/> places it where its preview shows it, or,
    /// for a programmable chip let go over the programmer, <see cref="MoveChipToProgrammer"/>. Nothing is sent when it is let
    /// go where it was, or when a part with two leads is let go away from holes. The logic thread refuses a move onto a red
    /// preview, and the part stays where it was.
    /// </summary>
    public void DropGrabbed(PaintPoint at)
    {
        if (_move is not { } move)
            return;
        _move = move with { At = at };
        var target = MoveTargetOf(_move);
        _move = null;
        RefreshPreview();

        var placed = move.Part.Part.Part;
        if (move.Part.Part.Data.Content is not null && Layout.SocketAt(at) is { } programmer && programmer.Part.Part.Id != placed.Id)
        {
            if (placed.Socket != programmer.Part.Part.Id)
                Send(id => new MoveChipToProgrammer(id, placed.Id, programmer.Part.Part.Id));
            return;
        }

        if (target is not { CanGo: true } || target.IsWherePartIs(placed, move.Part.Part.Data.Probes.Count > 0))
            return;
        Send(id => new MovePart(id, placed.Id, target.Position, target.PlantedPins, target.Orientation));
    }

    // ---- Moving an end of a wire placed. ----

    /// <summary>Whether an end of a wire is held, by one of its plugs for a cable, to move it.</summary>
    public bool IsMovingEnd => _end is not null;

    /// <summary>Whether the end held is a cable's, which a double click leaves alone.</summary>
    public bool IsMovingCableEnd => _end is { Wire.Conductors: > 1 };

    /// <summary>
    /// The pointer pressed on the workbench with the hand empty: takes the end of a wire under it. An end in a hole, and a
    /// cable's end by any of its plugs, are taken whether or not the wire is selected; the end of a wire of one conductor
    /// on a pin only when it is selected, a drag from the pin drawing another wire otherwise. The wire of one conductor
    /// selected comes first, then, of several wires there, the one drawn last. Controls come first: the caller asks
    /// <see cref="PressControl"/> before.
    /// </summary>
    /// <returns>Whether an end was taken; otherwise the press is another gesture.</returns>
    public bool GrabEnd(PaintPoint at)
    {
        var selected = SelectedWire() is { Conductors: 1 } wire ? wire : null;
        _end = selected is null ? null : EndUnder(selected, at, pins: true);
        for (var i = Layout.Wires.Count - 1; i >= 0 && _end is null; i--)
            _end = EndUnder(Layout.Wires[i], at, pins: Layout.Wires[i].Conductors > 1);
        return _end is not null;
    }

    /// <summary>
    /// The end of <paramref name="wire"/> whose plug is nearest <paramref name="at"/>, within reach of it, or
    /// <see langword="null"/>; an end on pins only when <paramref name="pins"/> says so.
    /// </summary>
    private static EndGesture? EndUnder(LaidWire wire, PaintPoint at, bool pins)
    {
        EndGesture? found = null;
        var best = WorkbenchLayout.ReachMils;
        foreach (var side in (ReadOnlySpan<WireEndSide>)[WireEndSide.From, WireEndSide.To])
        {
            var end = side == WireEndSide.From ? wire.Wire.Wire.From : wire.Wire.Wire.To;
            if (!pins && end.First.Hole is null)
                continue;
            var plugs = (side == WireEndSide.From ? wire.FromPlugs : wire.ToPlugs) ?? [];
            for (var plug = 0; plug < plugs.Count; plug++)
            {
                var distance = Distance(plugs[plug], at);
                if (distance > best)
                    continue;
                best = distance;
                found = new EndGesture(wire, side, plug, end.Orientation, at);
            }
        }

        return found;
    }

    /// <summary>The plug grabbed follows the pointer to <paramref name="at"/>, its end with it: the preview shows where it would go.</summary>
    public void DragEndTo(PaintPoint at)
    {
        if (_end is not { } end)
            return;
        _end = end with { At = at, Dragged = true };
        RefreshPreview();
    }

    /// <summary>
    /// The end grabbed let go at <paramref name="at"/>: one <see cref="MoveWireEnd"/> for a full row, which the logic thread
    /// refuses if it is taken. Nothing is sent where there is no hole nor pin, or where the end was; a row that does not fit
    /// is refused with its reason. An end never dragged was clicked: its wire is selected.
    /// </summary>
    public void DropEnd(PaintPoint at)
    {
        if (_end is not { } end)
            return;
        _end = null;
        var wire = end.Wire.Wire.Wire;
        if (!end.Dragged)
        {
            Selected = new WorkbenchItem(wire.Id, IsWire: true);
            RefreshPreview();
            return;
        }

        var (row, _) = TargetOf(end with { At = at });
        RefreshPreview();
        if (row is null)
            return;
        if (row.Plugs.Count < row.Wanted || row.Fault is not null)
        {
            _refused(new Message(row.Fault!));
            return;
        }

        var moved = row.End;
        if (moved != (end.Side == WireEndSide.From ? wire.From : wire.To))
            Send(id => new MoveWireEnd(id, wire.Id, end.Side, moved));
    }

    /// <summary>Escape or a right click while an end is moved: the wire stays as it was, and nothing is sent.</summary>
    public void CancelEnd()
    {
        if (_end is null)
            return;
        _end = null;
        RefreshPreview();
    }

    /// <summary>
    /// Where the plugs of the end grabbed would be, plug 1 first, the plug grabbed on the hole or pin under the pointer, or
    /// under the pointer itself with none there; and the holes and pins they find, <see langword="null"/> with none under
    /// the pointer.
    /// </summary>
    private (CableRow? Row, IReadOnlyList<PaintPoint> Plugs) TargetOf(EndGesture end)
    {
        var wanted = end.Wire.Conductors;
        var step = end.Orientation.Rotate(new PaintPoint(Package.PinPitchMils, 0));
        var under = Layout.ConnectionAt(end.At);
        var anchor = under?.At ?? end.At;
        var plugs = new PaintPoint[wanted];
        List<(CircuitPoint Point, PaintPoint At)> found = [];
        for (var k = 0; k < wanted; k++)
        {
            plugs[k] = new PaintPoint(anchor.X + (k - end.Plug) * step.X, anchor.Y + (k - end.Plug) * step.Y);
            if (under is not null && ConnectionExactlyAt(plugs[k]) is { } plug)
                found.Add(plug);
        }

        return (under is null ? null : new CableRow(found, wanted, end.Orientation), plugs);
    }

    private PlacementPreview? PreviewOfEnd()
    {
        if (_end is not { Dragged: true } end || !_parts.TryGet(end.Wire.Wire.Wire.PartId, out var part))
            return null;
        var wire = end.Wire.Wire.Wire;
        var (row, plugs) = TargetOf(end);
        var (first, last) = end.Side == WireEndSide.From ? (plugs, end.Wire.ToPlugs ?? []) : (end.Wire.FromPlugs ?? [], plugs);
        var own = end.Side == WireEndSide.From ? wire.From : wire.To;

        var holes = new List<PaintPoint>();
        var taken = new List<PaintPoint>();
        foreach (var (point, where) in row?.Plugs ?? [])
        {
            if (point.Hole is not { } hole)
                continue;
            holes.Add(where);
            // The holes the end is in now are free for it; those of the other end are not.
            if (Layout.IsTaken(point.PartId, hole) && !own.Plugs.Contains(point))
                taken.Add(where);
        }

        List<PaintPoint> path = [first[0], .. end.Wire.Path.Skip(1).SkipLast(1), last[0]];
        var blocked = taken.Count > 0 || row is null || row.Fault is not null;
        return new PlacementPreview(part.Data, part.Data.Grade(wire.Grade), wire.Id, path[0], path, holes, taken, blocked,
            Orientation: end.Orientation, FirstPlugs: first, LastPlugs: last,
            Corners: [false, .. end.Wire.Bends.Select(bend => bend.Corner), false]);
    }

    /// <summary>
    /// An end of a wire held: the wire, which end, the plug grabbed, the Orientation the end is turned to and where
    /// the pointer is.
    /// </summary>
    private sealed record EndGesture(LaidWire Wire, WireEndSide Side, int Plug, Orientation Orientation, PaintPoint At, bool Dragged = false);

    // ---- Planting a probe's end. ----

    /// <summary>The probe's end held, once dragged, where it is now; <see langword="null"/> while none is.</summary>
    [ObservableProperty]
    public partial ProbeInHand? ProbeInHand { get; private set; }

    /// <summary>Whether an end of a probe is held.</summary>
    public bool IsMovingProbe => _probe is not null;

    /// <summary>
    /// The pointer pressed on the workbench with the hand empty: takes the end of a probe under it, the tip or the ground,
    /// in its hole or resting on its instrument. Controls come first: the caller asks <see cref="PressControl"/> before.
    /// </summary>
    /// <returns>Whether an end was taken; otherwise the press is another gesture.</returns>
    public bool GrabProbe(PaintPoint at)
    {
        _probe = null;
        var best = WorkbenchLayout.ReachMils;
        foreach (var part in Layout.Parts)
        {
            var probes = part.Part.Data.Probes;
            for (var probe = 0; probe < probes.Count; probe++)
            {
                foreach (var isTip in (ReadOnlySpan<bool>)[true, false])
                {
                    var pin = isTip ? probes[probe].TipPin : probes[probe].GroundPin;
                    var distance = Distance(part.Pins[pin - 1], at);
                    if (distance > best)
                        continue;
                    best = distance;
                    _probe = new ProbeGesture(part, probe, isTip, at);
                }
            }
        }

        return _probe is not null;
    }

    /// <summary>The probe's end held follows the pointer to <paramref name="at"/>.</summary>
    public void DragProbeTo(PaintPoint at)
    {
        if (_probe is not { } probe)
            return;
        _probe = probe with { At = at, Dragged = true };
        var hole = Layout.HoleAt(at);
        var blocked = hole is not null && CircuitPoint.AtHole(hole.HolderId, hole.Name) != probe.Held && Layout.IsTaken(hole.HolderId, hole.Name);
        ProbeInHand = new ProbeInHand(probe.Part.Part.Part.Id, probe.Probe, probe.IsTip, probe.Part.Pins[probe.Pin - 1], hole?.At ?? at, blocked);
    }

    /// <summary>
    /// The probe's end let go at <paramref name="at"/>: one <see cref="PlaceProbe"/> plants it in the hole there, or unplugs it
    /// where there is none; the logic thread refuses a taken hole. An end never dragged was clicked: its instrument is selected.
    /// </summary>
    public void DropProbe(PaintPoint at)
    {
        if (_probe is not { } probe)
            return;
        CancelProbe();
        var placed = probe.Part.Part.Part;
        if (!probe.Dragged)
        {
            Selected = new WorkbenchItem(placed.Id, IsWire: false);
            return;
        }

        CircuitPoint? target = Layout.HoleAt(at) is { } hole ? CircuitPoint.AtHole(hole.HolderId, hole.Name) : null;
        if (target == probe.Held)
            return;
        var data = probe.Part.Part.Data.Probes[probe.Probe];
        var other = ProbeGesture.HoleOf(placed, probe.IsTip ? data.GroundPin : data.TipPin);
        Send(id => new PlaceProbe(id, placed.Id, probe.Probe, probe.IsTip ? target : other, probe.IsTip ? other : target));
    }

    /// <summary>Escape or a right click while a probe's end is held: it stays where it was, and nothing is sent.</summary>
    public void CancelProbe()
    {
        _probe = null;
        ProbeInHand = null;
    }

    /// <summary>A probe's end held: the instrument, which probe and which of its ends, and where the pointer is.</summary>
    private sealed record ProbeGesture(LaidPart Part, int Probe, bool IsTip, PaintPoint At, bool Dragged = false)
    {
        public int Pin => IsTip ? Part.Part.Data.Probes[Probe].TipPin : Part.Part.Data.Probes[Probe].GroundPin;

        /// <summary>The hole the end is planted in, if it is.</summary>
        public CircuitPoint? Held => HoleOf(Part.Part.Part, Pin);

        public static CircuitPoint? HoleOf(PlacedPart part, int pin)
        {
            foreach (var planted in part.PlantedPins)
            {
                if (planted.Pin == pin)
                    return CircuitPoint.AtHole(planted.HolderId, planted.Hole);
            }

            return null;
        }
    }

    // ---- Turning. ----

    /// <summary>
    /// <c>R</c>, or Shift+<c>R</c> the other way: turns, in this order, the cable's end being moved a quarter turn around the
    /// plug grabbed, the part in hand a quarter turn (not a part with two
    /// leads nor a wire), the part placed being moved a quarter turn, or the part selected to the next Orientation it fits
    /// in. A part selected that fits in none stays as it is, and a message says so.
    /// </summary>
    /// <param name="clockwise">Clockwise, or the other way.</param>
    public void Turn(bool clockwise = true)
    {
        var step = clockwise ? 1 : -1;
        if (_end is { } end)
        {
            // A wire of one conductor has no Orientation.
            if (end.Wire.Conductors > 1)
            {
                _end = end with { Orientation = end.Orientation.Turned(step) };
                RefreshPreview();
            }
            return;
        }

        if (Inventory.InHand is { } item)
        {
            // A cable's end being placed is turned too, each end on its own; a wire of one conductor has no Orientation.
            if (item.Gesture == PartGesture.Whole || IsCable(item.Data))
            {
                HandOrientation = HandOrientation.Turned(step);
                RefreshPreview();
            }
            return;
        }

        if (_move is { } move)
        {
            _move = move with { Turns = move.Turns + step };
            RefreshPreview();
            return;
        }

        if (Selected is { IsWire: false } selected && Layout.Part(selected.PlacedId) is { } part)
            TurnPlaced(part, step);
    }

    /// <summary>
    /// Turns a part placed to the next Orientation it fits in, the way <paramref name="step"/> goes. A part planted turns around
    /// the middle of its pins and is planted where they fall, never loose; a part lying loose turns around the middle of its
    /// body. The pivot is a whole number of mils of the part, so that four quarter turns bring it back exactly.
    /// </summary>
    private void TurnPlaced(LaidPart part, int step)
    {
        var placed = part.Part.Part;
        var data = part.Part.Data;
        // A chip in a socket takes the socket's Orientation.
        if (placed.IsInSocket)
            return;

        for (var turns = 1; turns < 4; turns++)
        {
            if (TurnedBy(part, step * turns) is not { } turned)
                continue;
            Send(id => new MovePart(id, placed.Id, turned.Position, turned.PlantedPins, turned.Orientation));
            return;
        }

        _refused(new Message(CannotTurnKey, MessageArgument.Key("part", data.NameKey)));
    }

    /// <summary>Where a part placed lands turned by <paramref name="quarterTurns"/>, or <see langword="null"/> when it does not fit there.</summary>
    private (WorkbenchPoint Position, IReadOnlyList<PlantedPin>? PlantedPins, Orientation Orientation)? TurnedBy(LaidPart part, int quarterTurns)
    {
        var placed = part.Part.Part;
        var data = part.Part.Data;
        var turn = Orientation.None.Turned(quarterTurns);

        if (data.Package is TwoLeadPackage)
        {
            // Its leads turn around their middle: the holes they fall in turn it.
            var pivot = Whole(new PaintPoint((part.Pins[0].X + part.Pins[1].X) / 2, (part.Pins[0].Y + part.Pins[1].Y) / 2));
            var holes = new LaidHole[2];
            for (var lead = 0; lead < 2; lead++)
            {
                if (Layout.HoleExactlyAt(pivot + turn.Rotate(part.Pins[lead] - pivot)) is not { } hole
                    || Layout.IsTakenByOther(hole.HolderId, hole.Name, placed.Id))
                    return null;
                holes[lead] = hole;
            }
            var position = new WorkbenchPoint((int)Math.Round(holes[0].At.X), (int)Math.Round(holes[0].At.Y));
            return (position, [new PlantedPin(1, holes[0].HolderId, holes[0].Name), new PlantedPin(2, holes[1].HolderId, holes[1].Name)], Orientation.None);
        }

        var orientation = part.Orientation.Turned(quarterTurns);
        var offsets = PackageGeometry.PinOffsets(data);
        // An instrument with probes lies on the workbench: what is planted of it are their ends, which stay where they are.
        var planted = data.Probes.Count == 0 && placed.PlantedPins.Count > 0;
        // A part planted turns around the middle of its pins; one whose pins are not in a row, around the middle of the box that
        // holds them, which stays on the pin pitch's half steps.
        var local = !planted
            ? PackageGeometry.Body(data, offsets, placed.Grade).Centre
            : data.Package is PinPatternPackage
                ? new PaintPoint((offsets.Min(pin => pin.X) + offsets.Max(pin => pin.X)) / 2, (offsets.Min(pin => pin.Y) + offsets.Max(pin => pin.Y)) / 2)
                : new PaintPoint(offsets.Average(pin => pin.X), offsets.Average(pin => pin.Y));
        local = Whole(local);
        var origin = part.Origin + part.Orientation.Rotate(local) - orientation.Rotate(local);
        var at = new WorkbenchPoint((int)Math.Round(origin.X), (int)Math.Round(origin.Y));
        if (!planted)
            return (at, null, orientation);

        return Layout.PlantExactly(data, new PaintPoint(at.XMils, at.YMils), orientation, placed.Id) is { } pins ? (at, pins, orientation) : null;
    }

    private static PaintPoint Whole(PaintPoint point) => new(Math.Round(point.X), Math.Round(point.Y));

    /// <summary>Escape or a right click while a part is moved: it stays where it was, and nothing is sent.</summary>
    public void CancelMove()
    {
        if (_move is null)
            return;
        _move = null;
        RefreshPreview();
    }

    private PlacementPreview? PreviewOfMove() => _move is { Dragged: true } move ? MoveTargetOf(move)?.Preview : null;

    /// <summary>Where the part grabbed would land, turned as the gesture turned it, with what it carries, and whether it can go there.</summary>
    private MoveTarget? MoveTargetOf(MoveGesture move)
    {
        var laid = move.Part;
        var data = laid.Part.Data;
        var placed = laid.Part.Part;
        var delta = move.At - move.From;
        var orientation = data.Package is TwoLeadPackage ? Orientation.None : laid.Orientation.Turned(move.Turns);
        WorkbenchPoint position;
        IReadOnlyList<PlantedPin>? planted = null;
        PaintPoint[] pins;
        var canGo = true;

        if (data.Package is TwoLeadPackage)
        {
            // It keeps the span of its leads, turned around their middle as the gesture turned it, its first lead in the
            // hole nearest where it is taken.
            var span = Orientation.None.Turned(move.Turns).Rotate(laid.Pins[1] - laid.Pins[0]);
            var middle = new PaintPoint((laid.Pins[0].X + laid.Pins[1].X) / 2, (laid.Pins[0].Y + laid.Pins[1].Y) / 2);
            var wanted = middle + delta - new PaintPoint(span.X / 2, span.Y / 2);
            var first = Layout.HoleAt(wanted);
            var second = first is null ? null : Layout.HoleExactlyAt(first.At + span);
            if (first is not null && second is not null)
            {
                pins = [first.At, second.At];
                planted = [new PlantedPin(1, first.HolderId, first.Name), new PlantedPin(2, second.HolderId, second.Name)];
            }
            else
            {
                pins = [wanted, wanted + span];
                canGo = false;
            }
            position = new WorkbenchPoint((int)Math.Round(pins[0].X), (int)Math.Round(pins[0].Y));
        }
        else
        {
            // The middle of its body follows the pointer, and it turns around it.
            var centre = PackageGeometry.Body(data, PackageGeometry.PinOffsets(data), placed.Grade).Centre;
            var origin = laid.Origin + laid.Orientation.Rotate(centre) + delta - orientation.Rotate(centre);
            if (data.Package is DipPackage or ModulePackage or PinPatternPackage && Layout.SnapPins(data, origin, orientation) is { } placement)
                (position, planted) = (placement.Position, placement.PlantedPins);
            else
                position = new WorkbenchPoint(OnGrid(origin.X), OnGrid(origin.Y));
            pins = PackageGeometry.PinOffsets(data);
            for (var i = 0; i < pins.Length; i++)
                pins[i] = new PaintPoint(position.XMils, position.YMils) + orientation.Rotate(pins[i]);
            // The ends of its probes stay in their holes.
            if (data.Probes.Count > 0)
            {
                foreach (var pin in placed.PlantedPins)
                    pins[pin.Pin - 1] = laid.Pins[pin.Pin - 1];
            }
            foreach (var pin in planted ?? [])
                pins[pin.Pin - 1] = Layout.PointOf(CircuitPoint.AtHole(pin.HolderId, pin.Hole)) ?? pins[pin.Pin - 1];
        }

        var taken = (planted ?? []).Where(pin => Layout.IsTakenByOther(pin.HolderId, pin.Hole, placed.Id)).Select(pin => pins[pin.Pin - 1]).ToList();
        var landed = new PaintPoint(position.XMils, position.YMils);
        var carried = CarriedBy(laid, landed - laid.Origin, ref canGo);
        // A part with holes or a socket turns only empty.
        canGo &= taken.Count == 0 && (orientation == laid.Orientation || carried.Count == 0);
        var preview = new PlacementPreview(data, data.Grade(placed.Grade), placed.Id, landed, pins,
            [.. (planted ?? []).Select(pin => pins[pin.Pin - 1])], taken, !canGo, carried, orientation);
        return new MoveTarget(position, planted, orientation, canGo, preview);
    }

    /// <summary>
    /// What a part moved by <paramref name="shift"/> carries, each where it would land: a chip in its socket and the parts
    /// planted in its holes alone move with it; a part with two leads held by it and by another part stretches, red beyond
    /// its reach; any other part held so is red, and the part cannot go.
    /// </summary>
    private List<PlacementPreview> CarriedBy(LaidPart carrier, PaintPoint shift, ref bool canGo)
    {
        var carried = new List<PlacementPreview>();
        var carrierId = carrier.Part.Part.Id;
        if (carrier.Part.Data.HolesAt(carrier.Part.Part.Grade).Count == 0 && carrier.Part.Data.Socket is null)
            return carried;

        foreach (var part in Layout.Parts)
        {
            var placed = part.Part.Part;
            // A probe's end planted in a board stays in its hole, and its instrument where it is.
            if (placed.Id == carrierId || part.Part.Data.Probes.Count > 0)
                continue;
            var held = placed.PlantedPins.Count(pin => pin.HolderId == carrierId);
            if (placed.Socket != carrierId && held == 0)
                continue;

            var data = part.Part.Data;
            var pins = new PaintPoint[part.Pins.Count];
            for (var i = 0; i < pins.Length; i++)
                pins[i] = part.Pins[i];
            foreach (var pin in placed.PlantedPins)
            {
                if (pin.HolderId == carrierId)
                    pins[pin.Pin - 1] += shift;
            }

            var whole = placed.Socket == carrierId || held == placed.PlantedPins.Count;
            if (whole)
            {
                for (var i = 0; i < pins.Length; i++)
                    pins[i] = part.Pins[i] + shift;
            }

            var blocked = false;
            if (!whole)
            {
                blocked = data.Package is not TwoLeadPackage twoLeads
                    || (twoLeads.MaxSpan is { } span && Math.Sqrt(SquaredLength(pins[1] - pins[0])) > span * Package.PinPitchMils);
            }
            canGo &= !blocked;
            var origin = whole ? part.Origin + shift : data.Package is TwoLeadPackage ? pins[0] : part.Origin;
            carried.Add(new PlacementPreview(data, data.Grade(placed.Grade), placed.Id, origin, pins, [], [], blocked));
        }

        return carried;
    }

    private static double SquaredLength(PaintPoint vector) => vector.X * vector.X + vector.Y * vector.Y;

    /// <summary>A part placed grabbed by its body: where the pointer took it, where it is now, and whether it moved yet.</summary>
    private sealed record MoveGesture(LaidPart Part, PaintPoint From, PaintPoint At, bool Dragged = false, int Turns = 0);

    /// <summary>Where a part moved would land, whether it can go there, and its preview.</summary>
    private sealed record MoveTarget(
        WorkbenchPoint Position, IReadOnlyList<PlantedPin>? PlantedPins, Orientation Orientation, bool CanGo, PlacementPreview Preview)
    {
        /// <summary>
        /// Whether it would land exactly where the part is: same position, same pins planted, same Orientation, out of any socket.
        /// The planted pins of a part with probes are their ends, which a move leaves alone.
        /// </summary>
        public bool IsWherePartIs(PlacedPart part, bool hasProbes) =>
            part.Socket is null && part.Position == Position && part.Orientation == Orientation && (hasProbes || part.PlantedPins.SequenceEqual(PlantedPins ?? []));
    }

    /// <summary>How many degrees a knob turns for each pixel of the pointer's travel, whatever the Zoom.</summary>
    public const double KnobDegreesPerPixel = 1;

    /// <summary>How many degrees a knob turns for each pixel while the player holds Shift: a quarter of the usual.</summary>
    public const double KnobFineDegreesPerPixel = 0.25;

    /// <summary>
    /// The pointer pressed on the workbench: if it is on a control of a part, operates it as a hand would. A
    /// selector turns to its next open position, back to the first after the last; a switch flips; a push-button is
    /// pressed until <see cref="ReleaseControl"/>; a knob is taken, to be turned by <see cref="DragControl"/>, and
    /// nothing is sent yet. Each other sends <see cref="SetControl"/>.
    /// </summary>
    /// <returns>Whether a control was under the pointer, so the press is no other gesture.</returns>
    public bool PressControl(PaintPoint at)
    {
        if (Layout.ControlAt(at) is not { } laid)
            return false;

        if (laid.Control.Kind == ControlKind.Knob)
        {
            _knob = new KnobGesture(laid, at, laid.Value);
            return true;
        }

        var value = laid.Control.Kind switch
        {
            ControlKind.Selector => (laid.Value + 1) % laid.Values,
            ControlKind.Switch => 1 - laid.Value,
            _ => 1,
        };
        if (laid.Control.Kind == ControlKind.PushButton)
            _held = laid;
        Send(id => new SetControl(id, laid.PlacedId, laid.Control.Id, value));
        return true;
    }

    /// <summary>
    /// The pointer moved with a knob taken: turns it clockwise for each pixel up or to the right, counterclockwise for
    /// each pixel down or to the left, <see cref="KnobDegreesPerPixel"/> degrees a pixel of the screen whatever the Zoom,
    /// finer with Shift, and sends <see cref="SetControl"/> each time its whole degree changes, so the effect shows as it
    /// turns. The knob stops at its two ends, and comes back as soon as the pointer does. Does nothing with no knob taken.
    /// </summary>
    /// <param name="at">Where the pointer is, on the workbench.</param>
    /// <param name="fine">Whether Shift is held.</param>
    public void DragControl(PaintPoint at, bool fine = false)
    {
        if (_knob is not { } knob)
            return;

        // Pixels of the screen, up and to the right positive, since the last move.
        var pixels = (at.X - knob.At.X + knob.At.Y - at.Y) * Zoom * PixelsPerMil;
        var last = knob.Control.Values - 1;
        var exact = Math.Clamp(knob.Exact + pixels * (fine ? KnobFineDegreesPerPixel : KnobDegreesPerPixel), 0, last);
        var value = (int)Math.Round(exact, MidpointRounding.AwayFromZero);
        _knob = knob with { At = at, Exact = exact, Value = value };
        if (value != knob.Value)
            Send(id => new SetControl(id, knob.Control.PlacedId, knob.Control.Control.Id, value));
    }

    /// <summary>The pointer let go: a push-button it held is released, a knob it turned is let go.</summary>
    public void ReleaseControl()
    {
        _knob = null;
        if (_held is not { } held)
            return;
        _held = null;
        Send(id => new SetControl(id, held.PlacedId, held.Control.Id, 0));
    }

    /// <summary>A knob taken: where the pointer was last, the angle it turns to exactly, and the whole degree sent last.</summary>
    private sealed record KnobGesture(LaidControl Control, PaintPoint At, double Exact, int Value)
    {
        public KnobGesture(LaidControl control, PaintPoint at, int value) : this(control, at, value, value) { }
    }

    /// <summary>The player asked, in the context menu of a part, to read its Datasheet; carries the part's id.</summary>
    public event EventHandler<string>? DatasheetRequested;

    /// <summary>The player asks to read the Datasheet of a part.</summary>
    public void RequestDatasheet(string partId)
    {
        ArgumentNullException.ThrowIfNull(partId);
        DatasheetRequested?.Invoke(this, partId);
    }

    /// <summary>The <b>Name</b> being typed for a part, while one is; <see langword="null"/> otherwise. Shown where the gesture began.</summary>
    [ObservableProperty]
    public partial PartRenaming? Renaming { get; private set; }

    /// <summary>
    /// The player starts renaming a placed part (the context menu's "Rename", F2, or a double click on its section's title in
    /// the Control panel): the field starts with its Name. A wire or a cable, a Ghost part and a part that is not there have none.
    /// </summary>
    /// <returns>Whether the part can be renamed.</returns>
    public bool BeginRename(int placedId, RenameOrigin origin = RenameOrigin.Workbench)
    {
        if (Layout.Part(placedId) is not { } part || part.Part.Standing == PartStanding.Ghost)
            return false;
        Renaming = new PartRenaming(placedId, origin, part.Part.Part.Name ?? "");
        return true;
    }

    /// <summary>
    /// The key of the model's translated name of a part the player named, under a point: what its tooltip says, since the Name hides
    /// the model's name on the workbench. <see langword="null"/> for a part with no Name, a wire and an empty place.
    /// </summary>
    public string? ModelNameKeyOfNamedPartAt(PaintPoint at) =>
        Layout.PartAt(at) is { Part: { Part.Name: not null } part } ? part.Data.NameKey : null;

    /// <summary>Starts renaming the part placed under a point, as its context menu's "Rename" does; wires are not renamed.</summary>
    /// <returns>Whether a part was there.</returns>
    public bool BeginRenameAt(PaintPoint at) => Layout.PartAt(at) is { } part && BeginRename(part.Part.Part.Id);

    /// <summary>F2: starts renaming the part selected, if a part is.</summary>
    /// <returns>Whether a part was selected.</returns>
    public bool BeginRenameSelected() => Selected is { IsWire: false } selected && BeginRename(selected.PlacedId);

    /// <summary>Enter: gives the part the Name typed, which an empty field takes away. Nothing is sent when it would change nothing.</summary>
    public void CommitRename()
    {
        if (Renaming is not { } renaming)
            return;
        Renaming = null;
        var name = PartNames.Normalize(renaming.Text);
        if (Layout.Part(renaming.PlacedId) is not { } part || name == part.Part.Part.Name)
            return;
        Send(id => new RenamePart(id, renaming.PlacedId, name ?? ""));
    }

    /// <summary>Escape: nothing changes.</summary>
    public void CancelRename() => Renaming = null;

    /// <summary>Asks for the Datasheet of the part placed under a point, if there is one; wires are not asked for.</summary>
    /// <returns>Whether a part was there.</returns>
    public bool RequestDatasheetAt(PaintPoint at)
    {
        if (Layout.PartAt(at) is not { } part)
            return false;
        RequestDatasheet(part.Part.Part.PartId);
        return true;
    }

    /// <summary>A click on the workbench: selects the part or wire under the pointer, or nothing.</summary>
    public void Select(PaintPoint at)
    {
        Selected = Layout.ItemAt(at);
    }

    /// <summary>Shift and a right click: removes the part or wire under the pointer, back to the Inventory.</summary>
    public void RemoveAt(PaintPoint at)
    {
        if (Layout.ItemAt(at) is { } item)
            Remove(item);
    }

    /// <summary>Delete: removes the part or wire selected, back to the Inventory.</summary>
    public void RemoveSelected()
    {
        if (Selected is { } item)
            Remove(item);
    }

    /// <summary>Escape: a wire being bent, a cable's end or a part being moved stays as it was; otherwise empties the hand and drops the selection.</summary>
    public void Cancel()
    {
        if (_end is not null)
        {
            CancelEnd();
            return;
        }
        if (_bend is not null)
        {
            CancelBend();
            return;
        }
        if (_move is not null)
        {
            CancelMove();
            return;
        }
        if (_probe is not null)
        {
            CancelProbe();
            return;
        }
        Inventory.EmptyHand();
        Selected = null;
    }

    // ---- Zoom and pan. ----

    /// <summary>The size of the viewport, in pixels, which the buttons zoom around the middle of.</summary>
    public void SetViewport(double width, double height) => (_viewportWidth, _viewportHeight) = (width, height);

    /// <summary>The point of the workbench under a point of the viewport.</summary>
    public PaintPoint ToWorkbench(double x, double y) =>
        new((x - PanX) / (Zoom * PixelsPerMil), (y - PanY) / (Zoom * PixelsPerMil));

    /// <summary>The point of the viewport over a point of the workbench.</summary>
    public (double X, double Y) ToViewport(PaintPoint point) =>
        (PanX + point.X * Zoom * PixelsPerMil, PanY + point.Y * Zoom * PixelsPerMil);

    /// <summary>The wheel: one step closer (positive) or further (negative), the point under the pointer staying put.</summary>
    public void ZoomAround(double steps, double x, double y) => SetZoom(Zoom * Math.Pow(ZoomStep, steps), x, y);

    /// <summary>The view dragged by the middle button, or with space held.</summary>
    public void PanBy(double dx, double dy)
    {
        PanX += dx;
        PanY += dy;
    }

    [RelayCommand]
    private void ZoomIn() => SetZoom(Zoom * ZoomStep, _viewportWidth / 2, _viewportHeight / 2);

    [RelayCommand]
    private void ZoomOut() => SetZoom(Zoom / ZoomStep, _viewportWidth / 2, _viewportHeight / 2);

    /// <summary>Shows the whole build, or the workbench's origin at zoom 1 while it is empty.</summary>
    [RelayCommand]
    private void ZoomToFit()
    {
        if (Layout.Parts.Count == 0 || _viewportWidth <= 0 || _viewportHeight <= 0)
        {
            (Zoom, PanX, PanY) = (1, HomePan, HomePan);
            return;
        }

        var bounds = Layout.Parts[0].Bounds;
        foreach (var part in Layout.Parts)
        {
            var (left, top) = (Math.Min(bounds.X, part.Bounds.X), Math.Min(bounds.Y, part.Bounds.Y));
            var (right, bottom) = (Math.Max(bounds.Right, part.Bounds.Right), Math.Max(bounds.Bottom, part.Bounds.Bottom));
            bounds = new PaintRectangle(left, top, right - left, bottom - top);
        }

        var zoom = Math.Min((_viewportWidth - 2 * HomePan) / (bounds.Width * PixelsPerMil), (_viewportHeight - 2 * HomePan) / (bounds.Height * PixelsPerMil));
        Zoom = Math.Clamp(zoom, MinimumZoom, MaximumZoom);
        PanX = _viewportWidth / 2 - bounds.Centre.X * Zoom * PixelsPerMil;
        PanY = _viewportHeight / 2 - bounds.Centre.Y * Zoom * PixelsPerMil;
    }

    private void SetZoom(double zoom, double x, double y)
    {
        var anchor = ToWorkbench(x, y);
        Zoom = Math.Clamp(zoom, MinimumZoom, MaximumZoom);
        PanX = x - anchor.X * Zoom * PixelsPerMil;
        PanY = y - anchor.Y * Zoom * PixelsPerMil;
    }

    // ---- Commands. ----

    private void Remove(WorkbenchItem item)
    {
        if (item.IsWire)
            Send(id => new RemoveWire(id, item.PlacedId));
        else
            Send(id => new RemovePart(id, item.PlacedId));
        if (Selected == item)
            Selected = null;
    }

    /// <summary>
    /// The player asks to undo the last change to the build: an <see cref="Game.Logic.Undo"/> goes to the logic thread, which
    /// does nothing when there is none. The hand stays as it is, a part in it included.
    /// During a gesture of the view model's (a part moved, a Bend or a cable's end dragged, a wire started with its first end planted), the
    /// undo cancels the gesture as Escape does, and stops there: nothing is sent.
    /// </summary>
    public void Undo(bool buyMissing = false)
    {
        if (!buyMissing && IsGestureUnderway)
        {
            Cancel();
            return;
        }

        Send(id => new Undo(id, buyMissing));
    }

    /// <summary>Whether a part is being moved, a Bend or a cable's end dragged, or a wire started: what an undo cancels instead of undoing.</summary>
    public bool IsGestureUnderway => _move is not null || _bend is not null || _end is not null || _probe is not null || _firstEnd is not null;

    /// <summary>The player asks to redo the last change undone: a <see cref="Game.Logic.Redo"/> goes to the logic thread.</summary>
    public void Redo(bool buyMissing = false)
    {
        // A redo changes the build under a gesture: it waits until the gesture is over.
        if (!buyMissing && IsGestureUnderway)
            return;

        Send(id => new Redo(id, buyMissing));
    }

    private void Send(Func<long, Command> command) => _channels.Send(command);

    private int NextPlacedId() => _nextPlacedId++;

    /// <summary>An id for a part placed by a command sent from outside the workbench, such as the Control panel's socket.</summary>
    public int ReservePlacedId() => NextPlacedId();

    private bool Exists(WorkbenchItem item) =>
        item.IsWire ? Layout.Wires.Any(wire => wire.Wire.Wire.Id == item.PlacedId) : Layout.Part(item.PlacedId) is not null;

    /// <summary>
    /// The grade a part is placed at: that of the copy in hand; otherwise that of its first line in the Inventory, or its
    /// first grade if it has none there.
    /// </summary>
    private string? GradeOf(PartData data)
    {
        if (Inventory.InHand is { } item && item.PartId == data.Id)
            return item.Grade;
        return Inventory.Items.FirstOrDefault(line => line.PartId == data.Id)?.Grade ?? data.LowestGrade.Id;
    }

    private static int OnGrid(double mils) => (int)Math.Round(mils / Package.PinPitchMils) * Package.PinPitchMils;

    internal static MessageArgument ToMessageArgument(EventArgument argument) => argument.Kind switch
    {
        EventArgumentKind.Key => MessageArgument.Key(argument.Name, argument.Text),
        EventArgumentKind.Number => MessageArgument.Number(argument.Name, argument.Number),
        _ => MessageArgument.Raw(argument.Name, argument.Text),
    };
}

/// <summary>A probe's end held and dragged, in thousandths of an inch.</summary>
/// <param name="PlacedId">The instrument's id in the build.</param>
/// <param name="Probe">The probe's index, in the order the instrument's data declares them.</param>
/// <param name="IsTip">Whether it is the tip; otherwise the ground.</param>
/// <param name="From">Where the end was when taken.</param>
/// <param name="At">Where it is now: the hole under the pointer, or the pointer.</param>
/// <param name="IsBlocked">Whether the hole there is taken.</param>
public sealed record ProbeInHand(int PlacedId, int Probe, bool IsTip, PaintPoint From, PaintPoint At, bool IsBlocked);

/// <summary>What the workbench highlights for a reference hovered, in thousandths of an inch.</summary>
/// <param name="Parts">The bounds of each part highlighted.</param>
/// <param name="Pins">Where each pin highlighted is.</param>
/// <param name="Labels">Each pin highlighted with its name, written whatever the zoom.</param>
public sealed record WorkbenchHighlights(IReadOnlyList<PaintRectangle> Parts, IReadOnlyList<PaintPoint> Pins, IReadOnlyList<PinTag> Labels)
{
    /// <summary>Nothing highlighted.</summary>
    public static WorkbenchHighlights None { get; } = new([], [], []);
}


/// <summary>What the workbench shows for the Net trace, in thousandths of an inch.</summary>
/// <param name="Wires">The path of each wire of the Net, along its curve, Bends included.</param>
/// <param name="Holes">Where each hole of the Net is.</param>
/// <param name="Pins">Each pin of the Net, where it is and its name.</param>
public sealed record WorkbenchNetTrace(IReadOnlyList<IReadOnlyList<PaintPoint>> Wires, IReadOnlyList<PaintPoint> Holes, IReadOnlyList<NetTracePin> Pins)
{
    /// <summary>No trace.</summary>
    public static WorkbenchNetTrace None { get; } = new([], [], []);

    /// <summary>Whether there is nothing to show.</summary>
    public bool IsEmpty => Wires.Count == 0 && Holes.Count == 0 && Pins.Count == 0;
}

/// <summary>A pin of the Net trace.</summary>
/// <param name="At">Where it is.</param>
/// <param name="Name">Its name on the datasheet, never translated.</param>
public sealed record NetTracePin(PaintPoint At, string Name);
