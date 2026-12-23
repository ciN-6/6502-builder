using RetroComputer.Game.Drawers;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.View.Screens;

/// <summary>
/// The career screen. Its code-behind handles the pointer on the drawers' tabs (a click selects a tab, a drag
/// drops it on another drawer) and on the Inventory's lines (a press takes the part in hand, to place with a
/// click on the workbench or by letting go over it), empties the hand on Escape or a right click, and routes the keys
/// that turn a part and undo or redo the build.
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
    private IPointer? _pressedPointer;
    private bool _wasInHand;
    private TopLevel? _topLevel;

    public CareerView()
    {
        InitializeComponent();
        AddHandler(PointerPressedEvent, OnPointerPressed);
        AddHandler(PointerMovedEvent, OnPointerMoved);
        AddHandler(PointerReleasedEvent, OnPointerReleased);
        AddHandler(PointerCaptureLostEvent, (_, _) => EndDrag());
        // The active panel follows the pointer and the keyboard, before and whether or not someone handles them.
        AddHandler(PointerPressedEvent, (_, e) => ActivateAt(e.Source), RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(GotFocusEvent, (_, e) => ActivateAt(e.Source), RoutingStrategies.Bubble, handledEventsToo: true);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // Escape empties the hand wherever the keyboard is, before whoever has it sees the key.
        _topLevel = TopLevel.GetTopLevel(this);
        _topLevel?.AddHandler(KeyDownEvent, OnKeyDownAnywhere, RoutingStrategies.Tunnel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _topLevel?.RemoveHandler(KeyDownEvent, OnKeyDownAnywhere);
        _topLevel = null;
    }

    private void OnKeyDownAnywhere(object? sender, KeyEventArgs e)
    {
        // The popup is modal: Enter buys the copy it offers, Escape refuses it, and no other shortcut gets through.
        if (DataContext is CareerViewModel { CopyPopup: { } popup })
        {
            if (IsFindShortcut(e))
            {
                // Nothing to find behind a modal window.
            }
            else if (e.Key == Key.Enter && popup.BuyCommand.CanExecute(null))
                popup.BuyCommand.Execute(null);
            else if (e.Key == Key.Escape)
                popup.RefuseCommand.Execute(null);
            else if (e.Key is Key.R or Key.Z or Key.Y)
                e.Handled = true;
            else
                return;
            e.Handled = true;
        }
        else if (IsFindShortcut(e))
        {
            // Ctrl+F is the active panel's, wherever the keyboard is; with none, nobody's (not even a source editor's).
            FindInActivePanel();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && CancelHand())
            e.Handled = true;
        // With the hand empty, Escape in a search field clears what was searched.
        else if (e.Key == Key.Escape && _topLevel?.FocusManager?.GetFocusedElement() is TextBox { Text.Length: > 0 } search
                 && search.Classes.Contains("search"))
        {
            search.Text = "";
            e.Handled = true;
        }
        // R turns the part in hand, moved or selected wherever the keyboard is, but never while the player types.
        else if (e.Key == Key.R && !IsTyping() && DataContext is CareerViewModel career)
        {
            career.Workbench.Turn(clockwise: !e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            e.Handled = true;
        }
        // Ctrl+Z undoes the build's last change, Ctrl+Shift+Z or Ctrl+Y redoes it (Cmd on macOS), wherever the keyboard
        // is, as R does: a text box, the hex view or a source editor keeps its own undo. Each repeat of the key sends one.
        else if (UndoShortcut(e) is { } redo && !IsTyping() && DataContext is CareerViewModel undoing)
        {
            // During a gesture (a part moved, a wire drawn or started, a drag from the Inventory) Ctrl+Z cancels it as
            // Escape does and stops there; with a part in hand and no drag it undoes, and the hand stays full.
            // A redo during a gesture or a drag would change the build under it: it is ignored.
            var gesture = undoing.Workbench.IsGestureUnderway || _pressedItem is not null;
            var cancelled = !redo && (CancelInventoryDrag() || Workbench.CancelGesture());
            if (cancelled || (redo && gesture))
            {
                // Nothing else to do: the gesture is over, or a redo is not welcome during it.
            }
            else if (!redo && undoing.Workbench.IsGestureUnderway)
                undoing.Workbench.Undo();
            else
                (redo ? undoing.RedoCommand : undoing.UndoCommand).Execute(null);
            e.Handled = true;
        }
    }

    /// <summary>Ctrl+F, or Cmd+F on macOS, with no other modifier.</summary>
    private static bool IsFindShortcut(KeyEventArgs e) =>
        e.Key == Key.F && e.KeyModifiers is KeyModifiers.Control or KeyModifiers.Meta;

    /// <summary>Opens the search of the active panel, if it has one.</summary>
    private void FindInActivePanel()
    {
        if (DataContext is not CareerViewModel { Drawers.ActivePanel.Content: { } content })
            return;
        var view = DrawerViews.SelectMany(drawer => drawer.GetVisualDescendants().OfType<IPanelSearch>())
            .FirstOrDefault(candidate => candidate is Control { IsEffectivelyVisible: true } control && ReferenceEquals(control.DataContext, content));
        view?.OpenSearch();
    }

    /// <summary>
    /// Makes active the panel under <paramref name="source"/>: the one a click or the keyboard reached, on its tab, its
    /// body or its background. The workbench leaves none; anything else (the top bar, a window above) changes nothing.
    /// </summary>
    private void ActivateAt(object? source)
    {
        if (DataContext is not CareerViewModel career)
            return;
        TabGroupViewModel? group = null;
        for (var element = source as Visual; element is not null; element = element.GetVisualParent())
        {
            if (element is Control { Name: "Workbench" })
            {
                career.Drawers.Activate(null);
                return;
            }

            if (element is not Control control)
                continue;
            if (control.Classes.Contains("tab") && control.DataContext is PanelViewModel tab)
            {
                career.Drawers.Activate(tab.Id);
                return;
            }

            if (control.Name == "Body" && group is not null)
            {
                career.Drawers.Activate(group.ActiveTab?.Id);
                return;
            }

            // The outermost one before the body is the group's own, the controls inside it inheriting its data context.
            if (control.DataContext is TabGroupViewModel found)
                group = found;
        }
    }

    /// <summary>Whether the key is the undo shortcut (false) or a redo shortcut (true); <see langword="null"/> for neither.</summary>
    private static bool? UndoShortcut(KeyEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) && !e.KeyModifiers.HasFlag(KeyModifiers.Meta))
            return null;
        return e.Key switch
        {
            Key.Z => e.KeyModifiers.HasFlag(KeyModifiers.Shift),
            Key.Y => true,
            _ => null,
        };
    }

    /// <summary>Whether the keyboard is in a text box, the Editor's hex view or a source editor, where an R is a letter typed.</summary>
    private bool IsTyping() =>
        _topLevel?.FocusManager?.GetFocusedElement() is TextBox or HexView
        || _topLevel?.FocusManager?.GetFocusedElement() is Visual visual && visual.FindAncestorOfType<AvaloniaEdit.TextEditor>(includeSelf: true) is not null;

    /// <summary>Empties the hand, the drag from the Inventory under way included.</summary>
    /// <returns>Whether there was a part in it.</returns>
    private bool CancelHand()
    {
        if (DataContext is not CareerViewModel { Workbench.Inventory: { InHand: not null } inventory })
            return false;
        inventory.EmptyHand();
        _pressedItem = null;
        _dragging = false;
        return true;
    }

    /// <summary>Empties the hand when a part of the Inventory is being dragged, as Escape does.</summary>
    /// <returns>Whether such a drag was under way.</returns>
    private bool CancelInventoryDrag()
    {
        if (_pressedItem is null)
            return false;
        if (!CancelHand())
        {
            // Nothing in hand any more: the drag still ends here, and the pointer is let go.
            _pressedPointer?.Capture(null);
            EndDrag();
        }
        return true;
    }

    private DrawerView[] DrawerViews => [LeftDrawer, RightDrawer, TopDrawer, BottomDrawer];

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var properties = e.GetCurrentPoint(this).Properties;
        if (properties.PointerUpdateKind == PointerUpdateKind.RightButtonPressed)
        {
            e.Handled = CancelHand();
            return;
        }

        if (!properties.IsLeftButtonPressed)
            return;

        if (InventoryItemAt(e.Source) is { } item)
        {
            _pressedItem = item;
            _pressedPointer = e.Pointer;
            _wasInHand = item.IsInHand;
            if (!_wasInHand)
                Inventory.TakeCommand.Execute(item);
            _pressedAt = e.GetPosition(this);
            _dragging = false;
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        // The "×" of a tab is a button of its own: it closes the panel, it neither selects nor drags the tab.
        if (TabAt(e.Source) is not { } tab || IsInCloseButton(e.Source))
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
        // A button pressed while another is held comes as a move, not as a press.
        if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed && CancelHand())
            return;

        if (_pressedItem is not null)
        {
            // The pointer is captured here: the workbench does not see it pass over it.
            Workbench.PointHandAt(e.GetPosition(this), this);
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
            foreach (var drawer in DrawerViews)
            {
                var side = ((DrawerViewModel)drawer.DataContext!).Side;
                var id = _pressedTab.Id;
                drawer.LightDropZones(end => Drawers.CanMovePanel(id, side, end));
            }
        }

        Canvas.SetLeft(DragGhost, position.X + 8);
        Canvas.SetTop(DragGhost, position.Y + 8);
        var zoneHeld = DropZoneAt(position) is not null;
        MarkDropTarget(zoneHeld ? null : DrawerAt(position));
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_pressedItem is { } item)
        {
            var at = e.GetPosition(this);
            if (InventoryItemAt(this.InputHitTest(at)) == item)
            {
                // A click: the part stays in hand, or goes back if it was there already.
                if (_wasInHand)
                    Inventory.TakeCommand.Execute(item);
            }
            else if (!Workbench.PlaceInHand(at, this, another: e.KeyModifiers.HasFlag(KeyModifiers.Shift)))
            {
                // Let go over a socket of the Control panel, the part goes in it; anywhere else, back to the Inventory.
                if (ControlSocketView.At(this.InputHitTest(at) as Visual)?.DataContext is not ControlSocketViewModel socket || !socket.PlaceInHand())
                    Inventory.EmptyHand();
            }

            e.Handled = true;
            e.Pointer.Capture(null);
            EndDrag();
            return;
        }

        if (_pressedTab is not { } tab || _pressedIn?.DataContext is not DrawerViewModel source)
            return;

        if (_dragging)
        {
            var at = e.GetPosition(this);
            if (DropZoneAt(at) is var (zoneDrawer, end))
                Drawers.MovePanel(tab.Id, zoneDrawer, end);
            else if (TabBarAt(this.InputHitTest(at)) is { } group)
                Drawers.MovePanel(tab.Id, group);
            else if (DrawerAt(at)?.DataContext is DrawerViewModel target)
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

    private InventoryViewModel Inventory => Career.Workbench.Inventory;

    private DrawersViewModel Drawers => Career.Drawers;

    private void EndDrag()
    {
        _pressedTab = null;
        _pressedIn = null;
        _pressedItem = null;
        _pressedPointer = null;
        _dragging = false;
        DragGhost.IsVisible = false;
        foreach (var drawer in DrawerViews)
            drawer.LightDropZones(null);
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

    /// <summary>The lit drop zone under <paramref name="position"/>, heating it, as the drawer's side and the end of its body.</summary>
    private (DrawerSide, DrawerEnd)? DropZoneAt(Point position)
    {
        (DrawerSide, DrawerEnd)? found = null;
        foreach (var drawer in DrawerViews)
        {
            if (drawer.HeatDropZoneAt(position, this) is { } end)
                found = (((DrawerViewModel)drawer.DataContext!).Side, end);
        }

        return found;
    }

    /// <summary>The tab group whose tab bar holds <paramref name="source"/>, if any.</summary>
    private static TabGroupViewModel? TabBarAt(object? source)
    {
        for (var element = source as Visual; element is not null; element = element.GetVisualParent())
        {
            if (element is Control control && control.Classes.Contains("tab-bar") && control.DataContext is TabGroupViewModel group)
                return group;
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

    private static bool IsInCloseButton(object? source)
    {
        for (var element = source as Visual; element is not null; element = element.GetVisualParent())
        {
            if (element is Control control && control.Classes.Contains("tab-close"))
                return true;
            if (element is DrawerView)
                return false;
        }

        return false;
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
