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
    private Point _gripStart;
    private double _sizeAtGripStart;

    public DrawerView()
    {
        InitializeComponent();
        Grip.PointerPressed += OnGripPressed;
        Grip.PointerMoved += OnGripMoved;
        Grip.PointerReleased += (_, e) => e.Pointer.Capture(null);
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

        DockPanel.SetDock(Strip, outer);
        DockPanel.SetDock(Grip, inner);
        StripTransform.LayoutTransform = upright ? new RotateTransform(90) : null;

        Grip.Cursor = new Cursor(upright ? StandardCursorType.SizeWestEast : StandardCursorType.SizeNorthSouth);
        if (upright)
            Grip.Width = GripThickness;
        else
            Grip.Height = GripThickness;

        Frame.BorderThickness = inner switch
        {
            Dock.Right => new Thickness(0, 0, 1, 0),
            Dock.Left => new Thickness(1, 0, 0, 0),
            Dock.Bottom => new Thickness(0, 0, 0, 1),
            _ => new Thickness(0, 1, 0, 0),
        };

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
