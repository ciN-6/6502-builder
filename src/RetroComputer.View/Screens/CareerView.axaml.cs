using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.View.Screens;

/// <summary>
/// The career screen. Its code-behind handles the pointer on the drawers' tabs (a click selects a tab, a drag
/// drops it on another drawer) and on the Inventory's lines (a click picks a part placed from hole to hole,
/// a drag drops a part on the workbench).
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
    private InventoryItemViewModel? _pressedItem;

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
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        if (InventoryItemAt(e.Source) is { } item)
        {
            _pressedItem = item;
            _pressedAt = e.GetPosition(this);
            _dragging = false;
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        if (TabAt(e.Source) is not { } tab)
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
        if (_pressedItem is { IsDragged: true } item)
        {
            var at = e.GetPosition(this);
            if (!_dragging && Distance(at, _pressedAt) < DragThreshold)
                return;

            _dragging = true;
            DragGhostText.Text = item.Name.Text;
            DragGhost.IsVisible = true;
            Canvas.SetLeft(DragGhost, at.X + 8);
            Canvas.SetTop(DragGhost, at.Y + 8);
            return;
        }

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
        if (_pressedItem is { } item)
        {
            if (_dragging)
                Workbench.DropPart(item.PartId, e.GetPosition(this), this);
            else
                Career.Workbench.Inventory.PickCommand.Execute(item);

            e.Handled = true;
            e.Pointer.Capture(null);
            EndDrag();
            return;
        }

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

    private CareerViewModel Career => (CareerViewModel)DataContext!;

    private DrawersViewModel Drawers => Career.Drawers;

    private void EndDrag()
    {
        _pressedTab = null;
        _pressedIn = null;
        _pressedItem = null;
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

    private static InventoryItemViewModel? InventoryItemAt(object? source)
    {
        for (var element = source as Visual; element is not null; element = element.GetVisualParent())
        {
            if (element is Control control && control.Classes.Contains("inventory-item"))
                return control.DataContext as InventoryItemViewModel;
            if (element is InventoryView)
                return null;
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
