using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Drawers;

namespace RetroComputer.View.Screens;

/// <summary>
/// The career screen. Its code-behind handles the pointer on the drawers' tabs: a click selects a tab, a drag
/// drops it on another drawer.
/// </summary>
public sealed partial class CareerView : UserControl
{
    /// <summary>How far the pointer goes, in device-independent pixels, before a press on a tab becomes a drag.</summary>
    private const double DragThreshold = 4;

    private PanelViewModel? _pressedTab;
    private DrawerView? _pressedIn;
    private Point _pressedAt;
    private bool _dragging;
    private DrawerView? _dropTarget;

    public CareerView()
    {
        InitializeComponent();
        AddHandler(PointerPressedEvent, OnPointerPressed);
        AddHandler(PointerMovedEvent, OnPointerMoved);
        AddHandler(PointerReleasedEvent, OnPointerReleased);
        AddHandler(PointerCaptureLostEvent, (_, _) => EndDrag());
    }

    private DrawerView[] DrawerViews => [LeftDrawer, RightDrawer, TopDrawer, BottomDrawer];

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || TabAt(e.Source) is not { } tab)
            return;

        _pressedTab = (PanelViewModel)tab.DataContext!;
        _pressedIn = tab.FindAncestorOfType<DrawerView>();
        _pressedAt = e.GetPosition(this);
        _dragging = false;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_pressedTab is null)
            return;

        var position = e.GetPosition(this);
        if (!_dragging && Distance(position, _pressedAt) < DragThreshold)
            return;

        if (!_dragging)
        {
            _dragging = true;
            DragGhostText.Text = _pressedTab.Title.Text;
            DragGhost.IsVisible = true;
        }

        Canvas.SetLeft(DragGhost, position.X + 8);
        Canvas.SetTop(DragGhost, position.Y + 8);
        MarkDropTarget(DrawerAt(position));
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_pressedTab is not { } tab || _pressedIn?.DataContext is not DrawerViewModel source)
            return;

        if (_dragging)
        {
            if (DrawerAt(e.GetPosition(this))?.DataContext is DrawerViewModel target)
                Drawers.MovePanel(tab.Id, target.Side);
        }
        else
        {
            source.SelectTabCommand.Execute(tab);
        }

        e.Handled = true;
        e.Pointer.Capture(null);
        EndDrag();
    }

    private DrawersViewModel Drawers => ((Presentation.Screens.CareerViewModel)DataContext!).Drawers;

    private void EndDrag()
    {
        _pressedTab = null;
        _pressedIn = null;
        _dragging = false;
        DragGhost.IsVisible = false;
        MarkDropTarget(null);
    }

    private void MarkDropTarget(DrawerView? target)
    {
        if (target == _dropTarget)
            return;

        _dropTarget?.Classes.Remove("drop-target");
        _dropTarget = target;
        _dropTarget?.Classes.Add("drop-target");
    }

    /// <summary>The drawer under <paramref name="position"/>, folded ones included, if any.</summary>
    private DrawerView? DrawerAt(Point position)
    {
        foreach (var drawer in DrawerViews)
        {
            if (drawer.TranslatePoint(default, this) is { } topLeft && new Rect(topLeft, drawer.Bounds.Size).Contains(position))
                return drawer;
        }

        return null;
    }

    private static Control? TabAt(object? source)
    {
        for (var element = source as Visual; element is not null; element = element.GetVisualParent())
        {
            if (element is Control control && control.Classes.Contains("tab") && control.DataContext is PanelViewModel)
                return control;
            if (element is DrawerView)
                return null;
        }

        return null;
    }

    private static double Distance(Point a, Point b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
}
