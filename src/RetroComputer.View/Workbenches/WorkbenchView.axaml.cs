using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.View.Workbenches;

/// <summary>
/// The workbench on screen. The window's frame loop hands its layers each snapshot and moves its effects on;
/// it turns the pointer and the keyboard into the view model's gestures: click to place the part in hand, drag
/// from hole to hole, click a wire then drag it to bend it, drag a part placed by its body to move it (a programmable chip to the programmer and back), click to
/// select, Shift and right click or Delete to remove, right click on a part for its menu, wheel to zoom, middle button or space and drag to pan.
/// </summary>
public sealed partial class WorkbenchView : UserControl, IFrameTarget
{
    /// <summary>How far the pointer goes, in device-independent pixels, before a press on a hole becomes a wire.</summary>
    private const double DragThreshold = 4;

    private FrameLoop? _frameLoop;
    private WorkbenchViewModel? _workbench;

    private bool _spaceHeld;
    private Point? _panningFrom;
    private Point _pressedAt;
    private bool _pressed;
    private bool _controlHeld;
    private PaintPoint? _wireFrom;
    private bool _partHeld;
    private bool _bending;

    /// <summary>Whether an end of a cable is held by one of its plugs.</summary>
    private bool _endHeld;

    /// <summary>Whether an end of a probe is held.</summary>
    private bool _probeHeld;
    private bool _dragged;

    /// <summary>Whether Alt is held, which turns the Net trace on while the pointer is over the workbench.</summary>
    private bool _altHeld;

    /// <summary>The pointer over the workbench, if it is.</summary>
    private PaintPoint? _tracePointAt;

    /// <summary>Whether the left button went down with a part in hand: the press only places it.</summary>
    private bool _placing;

    /// <summary>Whether that press was for the first lead or end, so that letting go elsewhere is for the second.</summary>
    private bool _firstEndOnPress;

    /// <summary>Where the pointer last was over the viewport, or null once it has left.</summary>
    private Point? _pointerAt;

    public WorkbenchView()
    {
        InitializeComponent();
        Viewport.PointerPressed += OnPointerPressed;
        Viewport.PointerMoved += OnPointerMoved;
        Viewport.PointerReleased += OnPointerReleased;
        Viewport.PointerExited += (_, _) =>
        {
            Effects.Hovered = null;
            _pointerAt = null;
            _tracePointAt = null;
            UpdateNetTrace();
            Effects.HoveredPin = null;
            _workbench?.PointHandAt(null);
        };
        Viewport.PointerWheelChanged += OnPointerWheelChanged;
        Viewport.PointerCaptureLost += (_, _) => EndGesture();
        Viewport.SizeChanged += (_, e) => _workbench?.SetViewport(e.NewSize.Width, e.NewSize.Height);
        KeyDown += OnKeyDown;
        KeyUp += OnKeyUp;
        RenameBox.KeyDown += OnRenameKeyDown;
        RenameBox.LostFocus += (_, _) => EndRenameBox(commit: true);
    }

    /// <summary>The pointer, captured by a drag from the Inventory, moved to <paramref name="position"/>, in <paramref name="relativeTo"/>'s coordinates.</summary>
    public void PointHandAt(Point position, Visual relativeTo) => _workbench?.PointHandAt(OnWorkbench(position, relativeTo));

    /// <summary>A drag from the Inventory let go at <paramref name="position"/>, in <paramref name="relativeTo"/>'s coordinates.</summary>
    /// <returns>Whether it was over the workbench.</returns>
    public bool PlaceInHand(Point position, Visual relativeTo, bool another)
    {
        if (OnWorkbench(position, relativeTo) is not { } at)
            return false;

        _workbench!.PlaceInHand(at, another);
        return true;
    }

    /// <summary>Takes the part placed with this id by its middle, to carry it from outside the workbench, as the Control panel's socket does.</summary>
    public bool GrabPlaced(int placedId) => _workbench?.GrabPlaced(placedId) ?? false;

    /// <summary>The part grabbed from outside is dragged to <paramref name="position"/>: previewed over the workbench, nothing shown elsewhere.</summary>
    public void DragGrabbedTo(Point position, Visual relativeTo)
    {
        if (_workbench is not { } workbench)
            return;
        if (OnWorkbenchHit(position, relativeTo) is { } at)
            workbench.MoveGrabbedTo(at);
        else
            workbench.ParkGrabbed();
    }

    /// <summary>The part grabbed from outside is let go at <paramref name="position"/>: placed over the workbench, left where it was anywhere else.</summary>
    public void DropGrabbedAt(Point position, Visual relativeTo)
    {
        if (_workbench is not { } workbench)
            return;
        if (OnWorkbenchHit(position, relativeTo) is { } at)
            workbench.DropGrabbed(at);
        else
            workbench.CancelMove();
    }

    /// <summary>The part grabbed from outside stays where it was.</summary>
    public void CancelGrab() => _workbench?.CancelMove();

    /// <summary>The point of the workbench under a position, if what is on top there belongs to the workbench and not to a panel above it.</summary>
    private PaintPoint? OnWorkbenchHit(Point position, Visual relativeTo) =>
        IsOnTop(position, relativeTo) ? OnWorkbench(position, relativeTo) : null;

    /// <summary>Whether the workbench is the topmost thing at a position: a panel laid over it hides it.</summary>
    private bool IsOnTop(Point position, Visual relativeTo)
    {
        if (TopLevel.GetTopLevel(this) is not { } top || relativeTo.TranslatePoint(position, top) is not { } at)
            return false;
        var hit = top.InputHitTest(at) as Visual;
        return hit is not null && (hit == this || this.IsVisualAncestorOf(hit));
    }

    /// <summary>The point of the workbench under the pointer, or <see langword="null"/> if it is not over the workbench.</summary>
    private PaintPoint? OnWorkbench(Point position, Visual relativeTo) =>
        _workbench is { } workbench && relativeTo.TranslatePoint(position, Viewport) is { } at && new Rect(Viewport.Bounds.Size).Contains(at)
            ? workbench.ToWorkbench(at.X, at.Y)
            : null;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_workbench is not null)
        {
            _workbench.PropertyChanged -= OnWorkbenchChanged;
            _workbench.BurntOut -= OnPartBurntOut;
            RenameBox.IsVisible = false;
        }

        _workbench = DataContext as WorkbenchViewModel;
        if (_workbench is null)
            return;

        _workbench.PropertyChanged += OnWorkbenchChanged;
        _workbench.BurntOut += OnPartBurntOut;
        _workbench.SetViewport(Viewport.Bounds.Width, Viewport.Bounds.Height);
        Build.Log = _workbench.Log;
        Preview.Log = _workbench.Log;
        Preview.Preview = _workbench.Preview;
        ApplyZoom();
        ElectricalState.Log = _workbench.Log;
        ApplyTransform();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _frameLoop = (TopLevel.GetTopLevel(this) as MainWindow)?.FrameLoop;
        _frameLoop?.Add(this);
        // Alt is followed whatever has the focus.
        if (TopLevel.GetTopLevel(this) is { } top)
        {
            top.AddHandler(KeyDownEvent, OnAltChanged, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
            top.AddHandler(KeyUpEvent, OnAltChanged, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _frameLoop?.Remove(this);
        _frameLoop = null;
        if (TopLevel.GetTopLevel(this) is { } top)
        {
            top.RemoveHandler(KeyDownEvent, OnAltChanged);
            top.RemoveHandler(KeyUpEvent, OnAltChanged);
        }
    }

    /// <summary>A snapshot of the career shown, straight to the layers that draw it: each decides whether to draw again.</summary>
    public void OnSnapshot(Snapshot snapshot)
    {
        Build.OnSnapshot(snapshot);
        ElectricalState.OnSnapshot(snapshot);
    }

    /// <summary>Moves the effects on by the real time since the previous frame.</summary>
    public void Advance(TimeSpan elapsed)
    {
        Effects.Advance(elapsed);
        ElectricalState.Advance(elapsed);
    }

    private void OnPartBurntOut(object? sender, PartBurntOut e) => ElectricalState.OnBurntOut(e.PlacedId);

    private void OnWorkbenchChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(WorkbenchViewModel.Zoom) or nameof(WorkbenchViewModel.PanX) or nameof(WorkbenchViewModel.PanY):
                if (e.PropertyName == nameof(WorkbenchViewModel.Zoom))
                    ApplyZoom();
                ApplyTransform();
                UpdateHoveredPin();
                break;
            case nameof(WorkbenchViewModel.Selected) or nameof(WorkbenchViewModel.Layout):
                Effects.Selection = SelectionOutline();
                if (e.PropertyName == nameof(WorkbenchViewModel.Layout))
                    UpdateHoveredPin();
                break;
            case nameof(WorkbenchViewModel.Preview):
                Preview.Preview = _workbench!.Preview;
                break;
            case nameof(WorkbenchViewModel.ProbeInHand):
                Effects.ProbeInHand = _workbench!.ProbeInHand;
                Effects.InvalidateVisual();
                break;
            case nameof(WorkbenchViewModel.Renaming):
                ShowRenameBox();
                break;
            case nameof(WorkbenchViewModel.SelectedBends):
                Effects.Bends = _workbench!.SelectedBends;
                Effects.InvalidateVisual();
                break;
            case nameof(WorkbenchViewModel.NetTrace):
                Effects.NetTrace = _workbench!.NetTrace;
                Effects.InvalidateVisual();
                break;
            case nameof(WorkbenchViewModel.Highlights):
                Effects.Highlights = _workbench!.Highlights;
                Effects.InvalidateVisual();
                break;
        }
    }

    private void ApplyZoom()
    {
        if (_workbench is not { } workbench)
            return;
        Build.Zoom = workbench.Zoom;
        Preview.Zoom = workbench.Zoom;
        Effects.Zoom = workbench.Zoom;
        ElectricalState.Zoom = workbench.Zoom;
    }

    private void ApplyTransform()
    {
        if (_workbench is { } workbench)
            Layers.RenderTransform = new MatrixTransform(new Matrix(workbench.Zoom, 0, 0, workbench.Zoom, workbench.PanX, workbench.PanY));
    }

    /// <summary>The longest time between two presses for a double click; the platform's, unless set.</summary>
    public TimeSpan? DoubleClickTime { get; set; }

    private ulong _lastPressTime;
    private Point _lastPressAt;
    private bool _afterPress;
    private bool _secondPress;

    /// <summary>Whether this press follows the previous one close enough in time and space: counted here, as the platform's click count depends on the speed of the frame.</summary>
    private bool IsSecondPress(PointerPressedEventArgs e, Point at)
    {
        var time = DoubleClickTime ?? Application.Current?.PlatformSettings?.GetDoubleTapTime(PointerType.Mouse) ?? TimeSpan.FromMilliseconds(500);
        var second = _afterPress && e.Timestamp - _lastPressTime <= time.TotalMilliseconds && Distance(at, _lastPressAt) < DragThreshold;
        _afterPress = !second;
        _lastPressTime = e.Timestamp;
        _lastPressAt = at;
        return second;
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_workbench is not { } workbench)
            return;

        Viewport.Focus();
        _altHeld = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        var point = e.GetCurrentPoint(Viewport);
        var at = point.Position;
        if (point.Properties.IsMiddleButtonPressed || (point.Properties.IsLeftButtonPressed && _spaceHeld))
        {
            _panningFrom = at;
        }
        else if (point.Properties.IsRightButtonPressed && (workbench.IsMoving || workbench.IsBending || workbench.IsMovingEnd || workbench.IsMovingProbe))
        {
            // A part being moved stays where it was, a wire being bent or whose end is being moved as it was.
            workbench.CancelEnd();
            workbench.CancelProbe();
            workbench.CancelMove();
            workbench.CancelBend();
            EndGesture();
            e.Handled = true;
            return;
        }
        else if (point.Properties.IsRightButtonPressed)
        {
            // With a part in hand, the career screen empties it: nothing is removed and no menu opens.
            if (workbench.Inventory.InHand is not null)
                return;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                // Shift and a right click remove: a Bend of the wire selected (the wire stays), else the part or wire there.
                var onWorkbench = workbench.ToWorkbench(at.X, at.Y);
                if (!workbench.RemoveBendAt(onWorkbench))
                    workbench.RemoveAt(onWorkbench);
            }
            else
            {
                // A right click alone destroys nothing: on a part, it opens the part's menu.
                OpenPartMenu(workbench, at);
            }
            e.Handled = true;
            return;
        }
        else if (point.Properties.IsLeftButtonPressed && workbench.Inventory.InHand is { } inHand)
        {
            _placing = true;
            _pressedAt = at;
            _dragged = false;
            _firstEndOnPress = inHand.Gesture != PartGesture.Whole && !workbench.IsFirstEndPlanted;
            if (_firstEndOnPress)
                workbench.PlaceInHand(workbench.ToWorkbench(at.X, at.Y));
        }
        else if (point.Properties.IsLeftButtonPressed && workbench.PressControl(workbench.ToWorkbench(at.X, at.Y)))
        {
            // A control operated: held until the pointer lets go, for a push-button.
            _controlHeld = true;
        }
        else if (point.Properties.IsLeftButtonPressed)
        {
            _pressed = true;
            _pressedAt = at;
            _dragged = false;
            // A second press close to the first is a double click only if it is let go without a drag: a click then a quick
            // drag from the same place still bends the wire.
            _secondPress = IsSecondPress(e, at);
            var onWorkbench = workbench.ToWorkbench(at.X, at.Y);
            // A press on a wire's end takes it (on a pin, only the wire selected's); on the wire selected, it bends it, before the holes under it; on a
            // part's body, it grabs the part to move it; on a hole or a free pin, it draws a wire.
            // A probe's end first: it rests on its instrument's body, and its lead is drawn over the wires.
            _probeHeld = workbench.GrabProbe(onWorkbench);
            _endHeld = !_probeHeld && workbench.GrabEnd(onWorkbench);
            _bending = !_probeHeld && !_endHeld && workbench.GrabWire(onWorkbench);
            _partHeld = !_probeHeld && !_endHeld && !_bending && workbench.GrabPart(onWorkbench);
            _wireFrom = _probeHeld || _endHeld || _partHeld || _bending ? null : workbench.Layout.ConnectionAt(onWorkbench)?.At;
        }
        else
        {
            return;
        }

        e.Pointer.Capture(Viewport);
        e.Handled = true;
        UpdateNetTrace();
    }

    /// <summary>The context menu of the part under a point of the viewport: "Rename" first, which begins typing its Name, then "Datasheet", which opens the part's Datasheet. None where no part is, nor where a wire is drawn over it.</summary>
    private void OpenPartMenu(WorkbenchViewModel workbench, Point at)
    {
        var onWorkbench = workbench.ToWorkbench(at.X, at.Y);
        // A wire or a Bend of the wire selected comes before the part under it, and a right click alone does nothing to it.
        if (workbench.IsBendAt(onWorkbench) || workbench.Layout.ItemAt(onWorkbench) is not { IsWire: false })
            return;
        var rename = new MenuItem { Header = (Application.Current as App)?.Localizer["core.ui.part.rename"] ?? "Rename", Classes = { "rename" } };
        rename.Click += (_, _) => workbench.BeginRenameAt(onWorkbench);
        var item = new MenuItem { Header = (Application.Current as App)?.Localizer["core.ui.part.datasheet"] ?? "Datasheet", Classes = { "datasheet" } };
        item.Click += (_, _) => workbench.RequestDatasheetAt(onWorkbench);
        PartMenu = new ContextMenu { Items = { rename, item } };
        PartMenu.Open(Viewport);
    }

    /// <summary>The menu opened over a part, kept for whoever drives the view.</summary>
    public ContextMenu? PartMenu { get; private set; }

    /// <summary>The pin under the pointer is named whatever the hand holds; with a part in hand, its preview marks the holes instead.</summary>
    private void UpdateHoveredPin()
    {
        if (_workbench is not { } workbench || _pointerAt is not { } at)
        {
            Effects.HoveredPin = null;
            return;
        }

        Effects.HoveredPin = workbench.Layout.PinTagAt(workbench.ToWorkbench(at.X, at.Y));
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_workbench is not { } workbench)
            return;

        // A button pressed while another is held comes as a move, not as a press: a right click, with or without Shift,
        // cancels the move or the bend in progress there too, and opens no menu.
        if (e.GetCurrentPoint(Viewport).Properties.IsRightButtonPressed && (workbench.IsMoving || workbench.IsBending || workbench.IsMovingEnd || workbench.IsMovingProbe))
        {
            workbench.CancelEnd();
            workbench.CancelProbe();
            workbench.CancelMove();
            workbench.CancelBend();
            EndGesture();
            return;
        }

        var at = e.GetPosition(Viewport);
        var onWorkbench = workbench.ToWorkbench(at.X, at.Y);
        _pointerAt = at;
        UpdateHoveredPin();
        UpdateModelTip(workbench, onWorkbench);
        Effects.Hovered = workbench.Inventory.InHand is null ? workbench.Layout.ConnectionAt(onWorkbench)?.At : null;
        _altHeld = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        _tracePointAt = onWorkbench;
        UpdateNetTrace();

        if (_panningFrom is { } from)
        {
            workbench.PanBy(at.X - from.X, at.Y - from.Y);
            _panningFrom = at;
            PointHandAt(at, Viewport);
            return;
        }

        PointHandAt(at, Viewport);
        if (_controlHeld)
        {
            // A knob taken turns with the pointer, finer with Shift; any other control ignores it.
            workbench.DragControl(onWorkbench, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            return;
        }
        if (!_pressed && !_placing)
            return;
        if (!_dragged && Distance(at, _pressedAt) >= DragThreshold)
            _dragged = true;
        if (_dragged && _wireFrom is { } start)
            Effects.WireInProgress = (start, Effects.Hovered ?? onWorkbench);
        if (_dragged && _partHeld)
        {
            // Over a panel laid above the workbench, such as a socket of the Control panel, nothing is previewed.
            if (IsOnTop(e.GetPosition(this), this))
                workbench.MoveGrabbedTo(onWorkbench);
            else
                workbench.ParkGrabbed();
        }
        if (_dragged && _bending)
            workbench.DragBendTo(onWorkbench);
        if (_dragged && _endHeld)
            workbench.DragEndTo(onWorkbench);
        if (_dragged && _probeHeld)
            workbench.DragProbeTo(onWorkbench);
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_workbench is not { } workbench)
            return;

        if (_placing)
        {
            // A drag from hole to hole plants both ends; letting go on the hole the first is in is only its click.
            var at = e.GetPosition(Viewport);
            if (!_firstEndOnPress || (_dragged && workbench.IsFirstEndPlanted && !IsSameConnection(workbench, _pressedAt, at)))
                PlaceInHand(at, Viewport, another: e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        }
        else if (_pressed)
        {
            var at = e.GetPosition(Viewport);
            if (_dragged && _wireFrom is not null)
                workbench.ConnectHoles(workbench.ToWorkbench(_pressedAt.X, _pressedAt.Y), workbench.ToWorkbench(at.X, at.Y));
            else if (_dragged && _partHeld)
                DropPartHeld(workbench, e, at);
            else if (_dragged && _bending)
                workbench.DropBend();
            else if (_probeHeld)
                // Dragged or not: an end only clicked selects its instrument.
                workbench.DropProbe(workbench.ToWorkbench(at.X, at.Y));
            else if (!_dragged && _secondPress && !workbench.IsMovingCableEnd && workbench.DoubleClickAt(workbench.ToWorkbench(at.X, at.Y)))
            {
                // A double click on the wire selected adds a Corner or turns a Bend into one and back, and selects nothing else.
                workbench.CancelMove();
            }
            else if (_endHeld)
                // Dragged or not: an end only clicked selects its wire.
                workbench.DropEnd(workbench.ToWorkbench(at.X, at.Y));
            else if (!_dragged)
            {
                workbench.CancelMove();
                workbench.CancelBend();
                workbench.Select(workbench.ToWorkbench(at.X, at.Y));
            }
        }

        // A drag is no part of a double click.
        if (_dragged)
            _afterPress = false;
        e.Pointer.Capture(null);
        EndGesture();
        e.Handled = true;
        _altHeld = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        UpdateNetTrace();
    }

    /// <summary>
    /// The part grabbed let go: on a socket of the Control panel, a chip goes in it; on another panel above the workbench, it stays
    /// where it was; on the workbench, it is placed there.
    /// </summary>
    private void DropPartHeld(WorkbenchViewModel workbench, PointerReleasedEventArgs e, Point at)
    {
        if (TopLevel.GetTopLevel(this) is { } top && top.InputHitTest(e.GetPosition(top)) is Visual hit && !IsOnTop(e.GetPosition(this), this))
        {
            if (Screens.ControlSocketView.At(hit)?.DataContext is ControlSocketViewModel socket)
                workbench.DropGrabbedOnSocket(socket.ProgrammerId);
            else
                workbench.CancelMove();
            return;
        }

        workbench.DropGrabbed(workbench.ToWorkbench(at.X, at.Y));
    }

    private void OnPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (_workbench is not { } workbench)
            return;

        var at = e.GetPosition(Viewport);
        workbench.ZoomAround(e.Delta.Y, at.X, at.Y);
        e.Handled = true;
    }

    private void OnAltChanged(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.LeftAlt or Key.RightAlt))
            return;
        _altHeld = e.RoutedEvent == KeyDownEvent;
        UpdateNetTrace();
    }

    /// <summary>
    /// The Net trace follows Alt and the pointer, and is off while a button is down (a wire pulled, a part moved or
    /// dragged, a Bend or a wire's end dragged, a part placed) or a part is in hand.
    /// </summary>
    private void UpdateNetTrace()
    {
        if (_workbench is not { } workbench)
            return;
        var active = _altHeld && !_pressed && !_placing && !_bending && !_partHeld && _tracePointAt is not null;
        workbench.TraceNetAt(active ? _tracePointAt : null);
    }

    /// <summary>A part the player named says its model's name on hover, since its Name hides it on the workbench.</summary>
    private void UpdateModelTip(WorkbenchViewModel workbench, PaintPoint onWorkbench)
    {
        var key = workbench.ModelNameKeyOfNamedPartAt(onWorkbench);
        ToolTip.SetTip(Viewport, key is null ? null : (Application.Current as App)?.Localizer[key] ?? key);
    }

    /// <summary>Shows the field of the Name being typed over its part, or hides it.</summary>
    private void ShowRenameBox()
    {
        if (_workbench is not { Renaming: { Origin: RenameOrigin.Workbench } renaming } workbench || workbench.Layout.Part(renaming.PlacedId) is not { } part)
        {
            RenameBox.IsVisible = false;
            return;
        }

        var (x, y) = workbench.ToViewport(new PaintPoint(part.Bounds.Centre.X, part.Bounds.Bottom));
        RenameBox.Margin = new Thickness(Math.Max(0, x - RenameBox.Width / 2), y + 4, 0, 0);
        RenameBox.MaxLength = renaming.MaxLength;
        RenameBox.Text = renaming.Text;
        RenameBox.IsVisible = true;
        // After the menu that began it has closed and given the focus back, which would end the field at once.
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (!RenameBox.IsVisible)
                return;
            RenameBox.Focus();
            RenameBox.SelectAll();
        }, Avalonia.Threading.DispatcherPriority.Input);
    }

    private void OnRenameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            EndRenameBox(commit: true);
        else if (e.Key == Key.Escape)
            EndRenameBox(commit: false);
        else
            return;
        e.Handled = true;
    }

    /// <summary>Enter or leaving the field gives the part the Name typed; Escape drops it.</summary>
    private void EndRenameBox(bool commit)
    {
        if (_workbench is not { Renaming: { Origin: RenameOrigin.Workbench } renaming } workbench || !RenameBox.IsVisible)
            return;
        if (commit)
        {
            renaming.Text = RenameBox.Text ?? "";
            workbench.CommitRename();
        }
        else
        {
            workbench.CancelRename();
        }
        RenameBox.IsVisible = false;
        Viewport.Focus();
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        // What is typed in the field of a Name is for the field.
        if (e.Source is TextBox)
            return;
        switch (e.Key)
        {
            case Key.F2:
                if (_workbench?.BeginRenameSelected() != true)
                    return;
                break;
            case Key.Delete:
                _workbench?.RemoveSelected();
                break;
            case Key.Escape:
                _workbench?.Cancel();
                EndGesture();
                break;
            case Key.Space:
                _spaceHeld = true;
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void OnKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space)
            _spaceHeld = false;
    }

    /// <summary>Ends a gesture of the pointer under way on the workbench, as Escape does: a wire drawn, a part moved, a Bend or a wire's end dragged.</summary>
    /// <returns>Whether there was one.</returns>
    public bool CancelGesture()
    {
        if (_workbench is not { } workbench || !(_pressed || _placing || workbench.IsMoving || workbench.IsBending || workbench.IsMovingEnd || workbench.IsMovingProbe))
            return false;
        workbench.Cancel();
        EndGesture();
        return true;
    }

    private void EndGesture()
    {
        if (_controlHeld)
        {
            _controlHeld = false;
            _workbench?.ReleaseControl();
        }
        _panningFrom = null;
        _pressed = false;
        _placing = false;
        _dragged = false;
        _wireFrom = null;
        if (_partHeld)
            _workbench?.CancelMove();
        if (_bending)
            _workbench?.CancelBend();
        if (_endHeld)
            _workbench?.CancelEnd();
        if (_probeHeld)
            _workbench?.CancelProbe();
        _endHeld = false;
        _probeHeld = false;
        _partHeld = false;
        _bending = false;
        Effects.WireInProgress = null;
        UpdateNetTrace();
    }

    private static bool IsSameConnection(WorkbenchViewModel workbench, Point a, Point b) =>
        workbench.Layout.ConnectionAt(workbench.ToWorkbench(a.X, a.Y)) == workbench.Layout.ConnectionAt(workbench.ToWorkbench(b.X, b.Y));

    /// <summary>The outline the effects layer draws around the part or along the wire selected.</summary>
    private IReadOnlyList<PaintPoint>? SelectionOutline()
    {
        if (_workbench is not { Selected: { } selected } workbench)
            return null;

        if (selected.IsWire)
            return workbench.Layout.Wires.FirstOrDefault(wire => wire.Wire.Wire.Id == selected.PlacedId)?.Curve.Samples.Select(sample => sample.At).ToList();

        if (workbench.Layout.Part(selected.PlacedId) is not { } part)
            return null;
        var box = part.Bounds.Inflate(20);
        return
        [
            new PaintPoint(box.X, box.Y), new PaintPoint(box.Right, box.Y), new PaintPoint(box.Right, box.Bottom),
            new PaintPoint(box.X, box.Bottom), new PaintPoint(box.X, box.Y),
        ];
    }

    private static double Distance(Point a, Point b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
}
