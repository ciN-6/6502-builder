using RetroComputer.Game.Drawers;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using RetroComputer.Presentation.Drawers;

namespace RetroComputer.View.Screens;

/// <summary>
/// One drawer. Its tabs sit on the screen's edge, turned upright on the left and right; its body opens beside
/// them, and its inner edge resizes it.
/// </summary>
public sealed partial class DrawerView : UserControl
{
    private const double GripThickness = 5;

    /// <summary>How far a drop zone reaches into the body from its end, along the edge.</summary>
    private const double DropZoneDepth = 48;

    private Point _gripStart;
    private double _sizeAtGripStart;

    public DrawerView()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => { Prototype.Look.Changed += Remark; Remark(); };
        DetachedFromVisualTree += (_, _) => Prototype.Look.Changed -= Remark;
        void Remark() => Prototype.Look.Mark(this);
        Grip.PointerPressed += OnGripPressed;
        Grip.PointerMoved += OnGripMoved;
        Grip.PointerReleased += (_, e) => e.Pointer.Capture(null);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty && Drawer is { } drawer)
            drawer.Length = drawer.Side is DrawerSide.Left or DrawerSide.Right ? Bounds.Height : Bounds.Width;
    }

    private Border DropZone(DrawerEnd end) => end == DrawerEnd.Start ? StartDropZone : EndDropZone;

    /// <summary>
    /// Lights the drop zone at each end of the open body for which <paramref name="allowed"/> says a group could be
    /// made there (ADR-0015), or puts them all out when it is null, as when no tab is dragged.
    /// </summary>
    public void LightDropZones(Func<DrawerEnd, bool>? allowed)
    {
        foreach (var end in Enum.GetValues<DrawerEnd>())
        {
            var zone = DropZone(end);
            zone.Classes.Set("lit", allowed is not null && Drawer?.IsExpanded == true && allowed(end));
            if (!zone.Classes.Contains("lit"))
                zone.Classes.Set("hot", false);
        }
    }

    /// <summary>The lit drop zone under <paramref name="position"/> (in <paramref name="relativeTo"/>'s coordinates), which it heats; the others cool.</summary>
    public DrawerEnd? HeatDropZoneAt(Point position, Visual relativeTo)
    {
        DrawerEnd? found = null;
        foreach (var end in Enum.GetValues<DrawerEnd>())
        {
            var zone = DropZone(end);
            var hot = zone.Classes.Contains("lit")
                && zone.TranslatePoint(default, relativeTo) is { } topLeft
                && new Rect(topLeft, zone.Bounds.Size).Contains(position);
            zone.Classes.Set("hot", hot);
            if (hot)
                found = end;
        }

        return found;
    }

    private DrawerViewModel? Drawer => DataContext as DrawerViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (Drawer is { } drawer)
            Arrange(drawer.Side);
    }

    private void Arrange(DrawerSide side)
    {
        var (outer, inner) = side switch
        {
            DrawerSide.Left => (Dock.Left, Dock.Right),
            DrawerSide.Right => (Dock.Right, Dock.Left),
            DrawerSide.Top => (Dock.Top, Dock.Bottom),
            _ => (Dock.Bottom, Dock.Top),
        };
        var upright = side is DrawerSide.Left or DrawerSide.Right;

        Classes.Set("upright", upright);
        Classes.Add(side.ToString().ToLowerInvariant());
        DockPanel.SetDock(Strip, outer);
        DockPanel.SetDock(Grip, inner);
        StripTransform.LayoutTransform = upright ? new RotateTransform(90) : null;

        Grip.Cursor = new Cursor(upright ? StandardCursorType.SizeWestEast : StandardCursorType.SizeNorthSouth);
        if (upright)
            Grip.MinWidth = GripThickness;
        else
            Grip.MinHeight = GripThickness;

        _ = inner switch
        {
            Dock.Right => new Thickness(0, 0, 1, 0),
            Dock.Left => new Thickness(1, 0, 0, 0),
            Dock.Bottom => new Thickness(0, 0, 0, 1),
            _ => new Thickness(0, 1, 0, 0),
        };

        var along = side is DrawerSide.Left or DrawerSide.Right;
        foreach (var end in Enum.GetValues<DrawerEnd>())
        {
            var zone = DropZone(end);
            var atStart = end == DrawerEnd.Start;
            if (along)
            {
                zone.Height = DropZoneDepth;
                zone.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
                zone.VerticalAlignment = atStart ? Avalonia.Layout.VerticalAlignment.Top : Avalonia.Layout.VerticalAlignment.Bottom;
            }
            else
            {
                zone.Width = DropZoneDepth;
                zone.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Stretch;
                zone.HorizontalAlignment = atStart ? Avalonia.Layout.HorizontalAlignment.Left : Avalonia.Layout.HorizontalAlignment.Right;
            }
        }

        var size = CompiledBinding.Create<DrawerViewModel, double>(drawer => drawer.Size);
        Body.Bind(upright ? WidthProperty : HeightProperty, size);
    }

    private void OnGripPressed(object? sender, PointerPressedEventArgs e)
    {
        if (Drawer is not { } drawer || !e.GetCurrentPoint(Grip).Properties.IsLeftButtonPressed)
            return;

        e.Pointer.Capture(Grip);
        _gripStart = e.GetPosition(TopLevel.GetTopLevel(this));
        _sizeAtGripStart = drawer.Size;
        e.Handled = true;
    }

    private void OnGripMoved(object? sender, PointerEventArgs e)
    {
        if (Drawer is not { } drawer || e.Pointer.Captured != Grip)
            return;

        var moved = e.GetPosition(TopLevel.GetTopLevel(this)) - _gripStart;
        var grown = drawer.Side switch
        {
            DrawerSide.Left => moved.X,
            DrawerSide.Right => -moved.X,
            DrawerSide.Top => moved.Y,
            _ => -moved.Y,
        };
        drawer.Resize(_sizeAtGripStart + grown);
    }
}
