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
/// wires are chosen here. Nothing is checked ahead: the logic thread decides, and a refusal comes back as
/// a <see cref="Rejected"/> event shown briefly.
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
    private readonly Action<string>? _techUnlocked;
    private int _nextPlacedId = 1;
    private IReadOnlyDictionary<string, string> _equipmentGrades = new Dictionary<string, string>();

    /// <summary>The push-button held down by the pointer, released when the pointer lets go.</summary>
    private LaidControl? _held;
    private long _topologyVersion = -1;
    private double _viewportWidth;
    private double _viewportHeight;

    /// <param name="channels">The three channels to the logic thread; commands are numbered with the other view models' if they are <see cref="ViewChannels"/>.</param>
    /// <param name="parts">The parts the game knows, to read their data.</param>
    /// <param name="localizer">Translates the Inventory's names.</param>
    /// <param name="refused">Shows the reason a command was refused.</param>
    /// <param name="log">The view's log; a new one unless given.</param>
    /// <param name="techUnlocked">Announces a tech unlocked, named by the key of its name; nothing unless given.</param>
    public WorkbenchViewModel(
        ILogicChannels channels, PartRegistry parts, Localizer localizer, Action<Message> refused, ViewLog? log = null,
        Action<string>? techUnlocked = null)
    {
        _channels = ViewChannels.Of(channels);
        _parts = parts;
        _refused = refused;
        _techUnlocked = techUnlocked;
        Log = log ?? new ViewLog();
        Inventory = new InventoryViewModel(parts, localizer);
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
        _equipmentGrades = snapshot.Career.EquipmentGrades;
        var topology = snapshot.Topology;
        if (topology.Version == _topologyVersion)
            return;

        _topologyVersion = topology.Version;
        foreach (var part in topology.Parts)
            _nextPlacedId = Math.Max(_nextPlacedId, part.Part.Id + 1);
        foreach (var wire in topology.Wires)
            _nextPlacedId = Math.Max(_nextPlacedId, wire.Wire.Id + 1);
        Layout = WorkbenchLayout.Of(topology);
        Highlights = HighlightsOf(Highlighted);
        if (Selected is { } selected && !Exists(selected))
            Selected = null;
    }

    /// <summary>An event of the logic thread: a refused command shows its reason, translated; a tech unlocked is announced.</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case Rejected rejected:
                _refused(new Message(rejected.MessageKey, [.. rejected.Arguments.Select(ToMessageArgument)]));
                break;
            case TechUnlocked unlocked:
                _techUnlocked?.Invoke(unlocked.NameKey);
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
        Highlights = HighlightsOf(target);
        Inventory.Highlight(target?.PartId);
    }

    private WorkbenchHighlights HighlightsOf(ReferenceTarget? target)
    {
        if (target is null)
            return WorkbenchHighlights.None;

        var parts = new List<PaintRectangle>();
        var pins = new List<PaintPoint>();
        foreach (var part in Layout.Parts)
        {
            if (part.Part.Part.PartId != target.PartId)
                continue;
            if (target.Pin is not { } pin)
                parts.Add(part.Bounds);
            else if (pin >= 1 && pin <= part.Pins.Count)
                pins.Add(part.Pins[pin - 1]);
        }

        return new WorkbenchHighlights(parts, pins);
    }

    // ---- Gestures. ----

    /// <summary>
    /// A part dragged from the Inventory and dropped at <paramref name="at"/>, which the pointer held it by
    /// the middle of its body. A DIP snaps to holes, straddling a breadboard's groove with pin 1 bottom
    /// left; a module dropped near holes plugs its connector into them, each pin on its own strip; any other
    /// part, or one dropped away from holes, lies on the workbench, on the pin pitch's grid. Equipment is
    /// placed at the grade the career owns.
    /// </summary>
    public void DropPart(string partId, PaintPoint at)
    {
        if (!_parts.TryGet(partId, out var part))
            return;

        var data = part.Data;
        var body = PackageGeometry.Body(data, PackageGeometry.PinOffsets(data));
        var origin = at - body.Centre;
        if (data.Package is DipPackage or ModulePackage && Layout.SnapPins(data, origin) is { } placement)
        {
            Send(id => new PlacePart(id, NextPlacedId(), partId, GradeOf(data), placement.Position, placement.PlantedPins));
            return;
        }

        var position = new WorkbenchPoint(OnGrid(origin.X), OnGrid(origin.Y));
        Send(id => new PlacePart(id, NextPlacedId(), partId, GradeOf(data), position));
    }

    /// <summary>
    /// A drag from one hole to another: places the part with two leads picked in the Inventory, its first
    /// lead in the first hole, or else draws a wire. A drag that does not start and end on a hole or a
    /// free pin does nothing.
    /// </summary>
    public void ConnectHoles(PaintPoint from, PaintPoint to)
    {
        if (Layout.ConnectionAt(from) is not { } start || Layout.ConnectionAt(to) is not { } end)
            return;

        var picked = Inventory.Picked;
        if (picked?.Gesture == PartGesture.HoleToHole && start.Point.Hole is not null && end.Point.Hole is not null)
        {
            var data = picked.Data!;
            var position = new WorkbenchPoint((int)Math.Round(start.At.X), (int)Math.Round(start.At.Y));
            Send(id => new PlacePart(id, NextPlacedId(), data.Id, GradeOf(data), position,
                [new PlantedPin(1, start.Point.PartId, start.Point.Hole), new PlantedPin(2, end.Point.PartId, end.Point.Hole)]));
            Inventory.Unpick();
            return;
        }

        var wire = picked?.Gesture == PartGesture.Wire ? picked : Inventory.FirstWire;
        if (wire?.Data is not { } wireData)
            return;
        Send(id => new AddWire(id, NextPlacedId(), wireData.Id, GradeOf(wireData), start.Point, end.Point));
    }

    /// <summary>Whether a programmable chip, such as an EEPROM, lies under the pointer, which a drag then moves.</summary>
    public bool IsChipAt(PaintPoint at) => Layout.PartAt(at) is { Part.Data.Content: not null };

    /// <summary>
    /// A programmable chip dragged from <paramref name="from"/> and dropped at <paramref name="to"/>: dropped on the
    /// programmer, it goes into its socket; taken from the socket and dropped near holes, it is planted there as a DIP
    /// dropped from the Inventory is. Anything else does nothing: moving a part across the breadboard is not a gesture yet.
    /// </summary>
    public void DragChip(PaintPoint from, PaintPoint to)
    {
        if (Layout.PartAt(from) is not { Part.Data.Content: not null } chip)
            return;

        var placed = chip.Part.Part;
        if (Layout.SocketAt(to) is { } programmer)
        {
            if (placed.Socket != programmer.Part.Part.Id)
                Send(id => new MoveChipToProgrammer(id, placed.Id, programmer.Part.Part.Id));
            return;
        }

        if (placed.Socket is not { } socket)
            return;
        if (Layout.SnapPins(chip.Part.Data, chip.Origin + (to - from)) is { } placement)
            Send(id => new MoveChipFromProgrammer(id, socket, placement.Position, placement.PlantedPins));
    }

    /// <summary>
    /// The pointer pressed on the workbench: if it is on a control of a part, operates it as a hand would. A
    /// selector turns to its next open position, back to the first after the last; a switch flips; a push-button is
    /// pressed until <see cref="ReleaseControl"/>. Each sends <see cref="SetControl"/>.
    /// </summary>
    /// <returns>Whether a control was under the pointer, so the press is no other gesture.</returns>
    public bool PressControl(PaintPoint at)
    {
        if (Layout.ControlAt(at) is not { } laid)
            return false;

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

    /// <summary>The pointer let go: a push-button it held is released.</summary>
    public void ReleaseControl()
    {
        if (_held is not { } held)
            return;
        _held = null;
        Send(id => new SetControl(id, held.PlacedId, held.Control.Id, 0));
    }

    /// <summary>A part clicked on the workbench, such as an instrument whose face opens.</summary>
    public event EventHandler<TopologyPart>? PartClicked;

    /// <summary>A click on the workbench: selects the part or wire under the pointer, or nothing.</summary>
    public void Select(PaintPoint at)
    {
        Selected = Layout.ItemAt(at);
        if (Selected is { IsWire: false } item && Layout.Part(item.PlacedId) is { } part)
            PartClicked?.Invoke(this, part.Part);
    }

    /// <summary>A right click: removes the part or wire under the pointer, back to the Inventory.</summary>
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

    /// <summary>Escape: puts down the part picked and drops the selection.</summary>
    public void Cancel()
    {
        Inventory.Unpick();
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

    private void Send(Func<long, Command> command) => _channels.Send(command);

    private int NextPlacedId() => _nextPlacedId++;

    private bool Exists(WorkbenchItem item) =>
        item.IsWire ? Layout.Wires.Any(wire => wire.Wire.Wire.Id == item.PlacedId) : Layout.Part(item.PlacedId) is not null;

    /// <summary>
    /// The grade a part is placed at: for equipment, the one the career owns; otherwise its first, until the
    /// Inventory tells grades apart.
    /// </summary>
    private string? GradeOf(PartData data)
    {
        if (data.Grades.Count == 0)
            return null;
        if (data.IsEquipment && _equipmentGrades.TryGetValue(data.Id, out var owned))
            return owned;
        return data.Grades[0].Id;
    }

    private static int OnGrid(double mils) => (int)Math.Round(mils / Package.PinPitchMils) * Package.PinPitchMils;

    internal static MessageArgument ToMessageArgument(EventArgument argument) => argument.Kind switch
    {
        EventArgumentKind.Key => MessageArgument.Key(argument.Name, argument.Text),
        EventArgumentKind.Number => MessageArgument.Number(argument.Name, argument.Number),
        _ => MessageArgument.Raw(argument.Name, argument.Text),
    };
}

/// <summary>What the workbench highlights for a reference hovered, in thousandths of an inch.</summary>
/// <param name="Parts">The bounds of each part highlighted.</param>
/// <param name="Pins">Where each pin highlighted is.</param>
public sealed record WorkbenchHighlights(IReadOnlyList<PaintRectangle> Parts, IReadOnlyList<PaintPoint> Pins)
{
    /// <summary>Nothing highlighted.</summary>
    public static WorkbenchHighlights None { get; } = new([], []);
}
