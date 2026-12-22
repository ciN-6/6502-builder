using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Drawers;

namespace RetroComputer.View.Screens;

/// <summary>
/// The handle on the start edge of a tab group (ADR-0015): dragged, it grows the group before it and shrinks this one
/// by the same share, or the other way round. Its data context is the group.
/// </summary>
public sealed class GroupHandle : Border
{
    private const double Thickness = 5;

    private double _startPosition;
    private double _startPointer;

    public GroupHandle()
    {
    }

    private GroupsPanel? Host => this.FindAncestorOfType<GroupsPanel>();

    private DrawerViewModel? Drawer => Host?.DataContext as DrawerViewModel;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (Host is not { } host)
            return;

        if (host.IsStacked)
        {
            Classes.Add("across");
            MinHeight = Thickness;
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Top;
            Cursor = new Cursor(StandardCursorType.SizeNorthSouth);
        }
        else
        {
            Classes.Add("along");
            MinWidth = Thickness;
            VerticalAlignment = VerticalAlignment.Stretch;
            HorizontalAlignment = HorizontalAlignment.Left;
            Cursor = new Cursor(StandardCursorType.SizeWestEast);
        }
    }

    private double Pointer(PointerEventArgs e)
    {
        var point = e.GetPosition(TopLevel.GetTopLevel(this));
        return Host?.IsStacked == true ? point.Y : point.X;
    }

    private double HostLength => Host is { } host ? (host.IsStacked ? host.Bounds.Height : host.Bounds.Width) : 0;

    /// <summary>The boundary before this group, as a fraction of the drawer's length, and the index of the group before it.</summary>
    private (int Before, double Position)? Boundary()
    {
        if (Drawer is not { } drawer || DataContext is not TabGroupViewModel group)
            return null;

        var index = drawer.Groups.IndexOf(group) - 1;
        if (index < 0)
            return null;

        var total = drawer.Groups.Sum(other => other.Share);
        return (index, drawer.Groups.Take(index + 1).Sum(other => other.Share) / total);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || Boundary() is not { } boundary)
            return;

        e.Pointer.Capture(this);
        _startPointer = Pointer(e);
        _startPosition = boundary.Position;
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (e.Pointer.Captured != this || Boundary() is not { } boundary || HostLength <= 0)
            return;

        Drawer!.MoveGroupHandle(boundary.Before, _startPosition + (Pointer(e) - _startPointer) / HostLength);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.Pointer.Captured == this)
            e.Pointer.Capture(null);
    }
}
