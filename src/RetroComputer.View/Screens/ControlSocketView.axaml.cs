using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Panels;
using RetroComputer.View.Workbenches;

namespace RetroComputer.View.Screens;

/// <summary>
/// The socket of a part in the Control panel. A press with a part in hand puts it in the socket; a press on the chip in the
/// socket takes it, and a drag carries it to the workbench, previewed as any part moved there, let go there to place it, let go
/// elsewhere or cancelled by Escape to leave it in the socket.
/// </summary>
public sealed partial class ControlSocketView : UserControl
{
    /// <summary>How far the pointer goes, in device-independent pixels, before a press on the chip becomes a drag.</summary>
    private const double DragThreshold = 4;

    private TopLevel? _top;
    private WorkbenchView? _workbench;
    private Point _pressedAt;
    private bool _dragged;

    /// <summary>One row of the ZIF socket's contacts: 14, as many as a 28-pin chip has on each side.</summary>
    public static IReadOnlyList<int> ContactRow { get; } = [.. Enumerable.Range(1, 14)];

    public ControlSocketView()
    {
        InitializeComponent();
        // A part with no socket gives it no view model: there is nothing to show.
        DataContextChanged += (_, _) => IsVisible = DataContext is not null;
        IsVisible = false;
        Socket.PointerPressed += OnPressed;
        Socket.PointerMoved += OnMoved;
        Socket.PointerReleased += OnReleased;
        Socket.PointerCaptureLost += (_, _) => End(cancel: true);
    }

    /// <summary>The socket view under a visual, itself included; <see langword="null"/> when it is not in one.</summary>
    public static ControlSocketView? At(Visual? visual) => visual?.FindAncestorOfType<ControlSocketView>(includeSelf: true);

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not ControlSocketViewModel socket || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        if (socket.PlaceInHand())
        {
            e.Handled = true;
            return;
        }

        if (socket.ChipId is not { } chip || !ReferenceEquals(e.Source, Chip) && !Chip.IsVisualAncestorOf(e.Source as Visual))
            return;
        _top = TopLevel.GetTopLevel(this);
        _workbench = _top?.GetVisualDescendants().OfType<WorkbenchView>().FirstOrDefault();
        if (_top is null || _workbench is null || !_workbench.GrabPlaced(chip))
            return;

        _pressedAt = e.GetPosition(_top);
        _dragged = false;
        e.Pointer.Capture(Socket);
        _top.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        e.Handled = true;
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (_workbench is null || _top is null)
            return;
        var at = e.GetPosition(_top);
        if (!_dragged && Distance(at, _pressedAt) < DragThreshold)
            return;
        _dragged = true;
        _workbench.DragGrabbedTo(at, _top);
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_workbench is null || _top is null)
            return;
        if (_dragged)
            _workbench.DropGrabbedAt(e.GetPosition(_top), _top);
        e.Pointer.Capture(null);
        End(cancel: false);
        e.Handled = true;
    }

    /// <summary>Escape while the chip is dragged: it stays in the socket.</summary>
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;
        End(cancel: true);
        e.Handled = true;
    }

    private void End(bool cancel)
    {
        if (_workbench is null)
            return;
        if (cancel)
            _workbench.CancelGrab();
        _top?.RemoveHandler(KeyDownEvent, OnKeyDown);
        _workbench = null;
        _top = null;
        _dragged = false;
    }

    private static double Distance(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
