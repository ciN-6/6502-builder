using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using RetroComputer.Modding;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.View.Workbenches;

/// <summary>
/// The workbench on screen. It runs the frame loop (events, then the latest snapshot to the view model and
/// to the layers, then effects, then the next snapshot asked for) and turns the pointer and the keyboard
/// into the view model's gestures: drag from hole to hole, click to select, right click or Delete to
/// remove, wheel to zoom, middle button or space and drag to pan.
/// </summary>
public sealed partial class WorkbenchView : UserControl
{
    /// <summary>How far the pointer goes, in device-independent pixels, before a press on a hole becomes a wire.</summary>
    private const double DragThreshold = 4;

    private TopLevel? _topLevel;
    private TimeSpan? _lastFrame;
    private WorkbenchViewModel? _workbench;

    private bool _spaceHeld;
    private Point? _panningFrom;
    private Point _pressedAt;
    private bool _pressed;
    private PaintPoint? _wireFrom;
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
        ApplyTransform();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _topLevel = TopLevel.GetTopLevel(this);
        _lastFrame = null;
        _topLevel?.RequestAnimationFrame(OnFrame);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _topLevel = null;
    }

    /// <summary>One frame, just before it is rendered.</summary>
    private void OnFrame(TimeSpan time)
    {
        if (_topLevel is null)
            return;

        if (_workbench is { } workbench)
        {
            workbench.TakeEvents();
            if (workbench.TryTakeSnapshot(out var snapshot))
            {
                Build.OnSnapshot(snapshot);
                ElectricalState.OnSnapshot(snapshot);
            }

            Effects.Advance(_lastFrame is { } last ? time - last : TimeSpan.Zero);
            workbench.RequestSnapshot();
        }

        _lastFrame = time;
        _topLevel.RequestAnimationFrame(OnFrame);
    }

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
        else if (point.Properties.IsLeftButtonPressed)
        {
            _pressed = true;
            _pressedAt = at;
            _dragged = false;
            _wireFrom = workbench.Layout.ConnectionAt(workbench.ToWorkbench(at.X, at.Y))?.At;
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
        _panningFrom = null;
        _pressed = false;
        _dragged = false;
        _wireFrom = null;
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
