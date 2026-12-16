using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.View.Workbenches;

/// <summary>
/// The workbench on screen. The window's frame loop hands its layers each snapshot and moves its effects on;
/// it turns the pointer and the keyboard into the view model's gestures: drag from hole to hole, drag a programmable chip
/// to the programmer and back, click to select, right click or Delete to
/// remove, wheel to zoom, middle button or space and drag to pan.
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
    private bool _chipHeld;
    private bool _dragged;

    public WorkbenchView()
    {
        InitializeComponent();
        Viewport.PointerPressed += OnPointerPressed;
        Viewport.PointerMoved += OnPointerMoved;
        Viewport.PointerReleased += OnPointerReleased;
        Viewport.PointerExited += (_, _) => Effects.Hovered = null;
        Viewport.PointerWheelChanged += OnPointerWheelChanged;
        Viewport.PointerCaptureLost += (_, _) => EndGesture();
        Viewport.SizeChanged += (_, e) => _workbench?.SetViewport(e.NewSize.Width, e.NewSize.Height);
        KeyDown += OnKeyDown;
        KeyUp += OnKeyUp;
    }

    /// <summary>A part dragged from the Inventory and dropped at <paramref name="position"/>, in <paramref name="relativeTo"/>'s coordinates.</summary>
    public bool DropPart(string partId, Point position, Visual relativeTo)
    {
        if (_workbench is null || relativeTo.TranslatePoint(position, Viewport) is not { } inViewport
            || !new Rect(Viewport.Bounds.Size).Contains(inViewport))
            return false;

        _workbench.DropPart(partId, _workbench.ToWorkbench(inViewport.X, inViewport.Y));
        return true;
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_workbench is not null)
            _workbench.PropertyChanged -= OnWorkbenchChanged;

        _workbench = DataContext as WorkbenchViewModel;
        if (_workbench is null)
            return;

        _workbench.PropertyChanged += OnWorkbenchChanged;
        _workbench.SetViewport(Viewport.Bounds.Width, Viewport.Bounds.Height);
        Build.Log = _workbench.Log;
        ElectricalState.Log = _workbench.Log;
        ApplyTransform();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _frameLoop = (TopLevel.GetTopLevel(this) as MainWindow)?.FrameLoop;
        _frameLoop?.Add(this);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _frameLoop?.Remove(this);
        _frameLoop = null;
    }

    /// <summary>A snapshot of the career shown, straight to the layers that draw it: each decides whether to draw again.</summary>
    public void OnSnapshot(Snapshot snapshot)
    {
        Build.OnSnapshot(snapshot);
        ElectricalState.OnSnapshot(snapshot);
    }

    /// <summary>Moves the effects on by the real time since the previous frame.</summary>
    public void Advance(TimeSpan elapsed) => Effects.Advance(elapsed);

    private void OnWorkbenchChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(WorkbenchViewModel.Zoom) or nameof(WorkbenchViewModel.PanX) or nameof(WorkbenchViewModel.PanY):
                ApplyTransform();
                break;
            case nameof(WorkbenchViewModel.Selected) or nameof(WorkbenchViewModel.Layout):
                Effects.Selection = SelectionOutline();
                break;
            case nameof(WorkbenchViewModel.Highlights):
                Effects.Highlights = _workbench!.Highlights;
                Effects.InvalidateVisual();
                break;
        }
    }

    private void ApplyTransform()
    {
        if (_workbench is { } workbench)
            Layers.RenderTransform = new MatrixTransform(new Matrix(workbench.Zoom, 0, 0, workbench.Zoom, workbench.PanX, workbench.PanY));
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_workbench is not { } workbench)
            return;

        Viewport.Focus();
        var point = e.GetCurrentPoint(Viewport);
        var at = point.Position;
        if (point.Properties.IsMiddleButtonPressed || (point.Properties.IsLeftButtonPressed && _spaceHeld))
        {
            _panningFrom = at;
        }
        else if (point.Properties.IsRightButtonPressed)
        {
            workbench.RemoveAt(workbench.ToWorkbench(at.X, at.Y));
            e.Handled = true;
            return;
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
            var onWorkbench = workbench.ToWorkbench(at.X, at.Y);
            // A press on a programmable chip's body drags the chip: the holes under it are out of reach.
            _chipHeld = workbench.IsChipAt(onWorkbench);
            _wireFrom = _chipHeld ? null : workbench.Layout.ConnectionAt(onWorkbench)?.At;
        }
        else
        {
            return;
        }

        e.Pointer.Capture(Viewport);
        e.Handled = true;
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_workbench is not { } workbench)
            return;

        var at = e.GetPosition(Viewport);
        var onWorkbench = workbench.ToWorkbench(at.X, at.Y);
        Effects.Hovered = workbench.Layout.ConnectionAt(onWorkbench)?.At;

        if (_panningFrom is { } from)
        {
            workbench.PanBy(at.X - from.X, at.Y - from.Y);
            _panningFrom = at;
            return;
        }

        if (!_pressed)
            return;
        if (!_dragged && Distance(at, _pressedAt) >= DragThreshold)
            _dragged = true;
        if (_dragged && _wireFrom is { } start)
            Effects.WireInProgress = (start, Effects.Hovered ?? onWorkbench);
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_workbench is not { } workbench)
            return;

        if (_pressed)
        {
            var at = e.GetPosition(Viewport);
            if (_dragged && _wireFrom is not null)
                workbench.ConnectHoles(workbench.ToWorkbench(_pressedAt.X, _pressedAt.Y), workbench.ToWorkbench(at.X, at.Y));
            else if (_dragged && _chipHeld)
                workbench.DragChip(workbench.ToWorkbench(_pressedAt.X, _pressedAt.Y), workbench.ToWorkbench(at.X, at.Y));
            else if (!_dragged)
                workbench.Select(workbench.ToWorkbench(at.X, at.Y));
        }

        e.Pointer.Capture(null);
        EndGesture();
        e.Handled = true;
    }

    private void OnPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (_workbench is not { } workbench)
            return;

        var at = e.GetPosition(Viewport);
        workbench.ZoomAround(e.Delta.Y, at.X, at.Y);
        e.Handled = true;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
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

    private void EndGesture()
    {
        if (_controlHeld)
        {
            _controlHeld = false;
            _workbench?.ReleaseControl();
        }
        _panningFrom = null;
        _pressed = false;
        _dragged = false;
        _wireFrom = null;
        _chipHeld = false;
        Effects.WireInProgress = null;
    }

    /// <summary>The outline the effects layer draws around the part or along the wire selected.</summary>
    private IReadOnlyList<PaintPoint>? SelectionOutline()
    {
        if (_workbench is not { Selected: { } selected } workbench)
            return null;

        if (selected.IsWire)
            return workbench.Layout.Wires.FirstOrDefault(wire => wire.Wire.Wire.Id == selected.PlacedId)?.Path;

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
