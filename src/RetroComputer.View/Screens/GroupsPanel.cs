using Avalonia;
using Avalonia.Controls;
using RetroComputer.Game.Drawers;
using RetroComputer.Presentation.Drawers;

namespace RetroComputer.View.Screens;

/// <summary>
/// Lays out the tab groups of a drawer along its edge (ADR-0015): stacked from top to bottom in a left or right
/// drawer, side by side in a top or bottom one, each taking its <see cref="TabGroupViewModel.Share"/> of the length.
/// Its data context is the drawer.
/// </summary>
public sealed class GroupsPanel : Panel
{
    private bool Stacked => DataContext is DrawerViewModel { Side: DrawerSide.Left or DrawerSide.Right };

    private DrawerViewModel? _watched;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_watched is not null)
            _watched.SharesChanged -= OnSharesChanged;
        _watched = DataContext as DrawerViewModel;
        if (_watched is not null)
            _watched.SharesChanged += OnSharesChanged;
        InvalidateMeasure();
    }

    private void OnSharesChanged(object? sender, EventArgs e) => InvalidateMeasure();

    /// <summary>Whether the groups are stacked from top to bottom, so a handle is dragged along Y; else along X.</summary>
    internal bool IsStacked => Stacked;

    protected override Size MeasureOverride(Size availableSize)
    {
        var length = Stacked ? availableSize.Height : availableSize.Width;
        var total = TotalShare();
        double along = 0, across = 0;
        foreach (var child in Children)
        {
            var part = double.IsInfinity(length) ? double.PositiveInfinity : length * ShareOf(child) / total;
            child.Measure(Stacked ? new Size(availableSize.Width, part) : new Size(part, availableSize.Height));
            along += Stacked ? child.DesiredSize.Height : child.DesiredSize.Width;
            across = Math.Max(across, Stacked ? child.DesiredSize.Width : child.DesiredSize.Height);
        }

        return Stacked ? new Size(across, along) : new Size(along, across);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var length = Stacked ? finalSize.Height : finalSize.Width;
        var total = TotalShare();
        double offset = 0;
        foreach (var child in Children)
        {
            var part = length * ShareOf(child) / total;
            child.Arrange(Stacked ? new Rect(0, offset, finalSize.Width, part) : new Rect(offset, 0, part, finalSize.Height));
            offset += part;
        }

        return finalSize;
    }

    private double TotalShare()
    {
        var total = Children.Sum(ShareOf);
        return total > 0 ? total : 1;
    }

    private static double ShareOf(Control child) =>
        child.DataContext is TabGroupViewModel { Share: > 0 } group ? group.Share : 1;
}
