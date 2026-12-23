using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.View.Screens;

/// <summary>
/// The section of one placed part in the Control panel: pointing at it highlights its part on the workbench, and a double click on
/// its title turns the title into a field to type the part's Name in (Enter gives it, Escape drops it).
/// </summary>
public sealed partial class ControlSectionView : UserControl
{
    private ulong _lastPressTime;
    private Point _lastPressAt;
    private bool _afterPress;

    public ControlSectionView()
    {
        InitializeComponent();
        AddHandler(PointerPressedEvent, OnPointerPressed, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        RenameBox.KeyDown += OnRenameKeyDown;
        RenameBox.LostFocus += (_, _) => EndRenameBox(commit: true);
    }

    /// <summary>The longest time between two presses for a double click; the platform's, unless set.</summary>
    public TimeSpan? DoubleClickTime { get; set; }

    private ControlSectionViewModel? Section => DataContext as ControlSectionViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        RenameBox.IsVisible = false;
        if (Section is { } section)
        {
            section.PropertyChanged -= OnSectionChanged;
            section.PropertyChanged += OnSectionChanged;
        }
    }

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        Section?.Point(true);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Section?.Point(false);
    }

    /// <summary>A double click on the frame's title; counted here, as the platform's click count depends on the speed of the frame.</summary>
    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (Section is not { } section || e.Source is not Visual source || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        var onTitle = source.GetSelfAndVisualAncestors().OfType<Control>().Any(control => control.Name == "PART_Title");
        var at = e.GetPosition(this);
        var time = DoubleClickTime ?? Application.Current?.PlatformSettings?.GetDoubleTapTime(PointerType.Mouse) ?? TimeSpan.FromMilliseconds(500);
        var second = _afterPress && onTitle && e.Timestamp - _lastPressTime <= time.TotalMilliseconds
            && Math.Abs(at.X - _lastPressAt.X) < 4 && Math.Abs(at.Y - _lastPressAt.Y) < 4;
        _afterPress = onTitle && !second;
        (_lastPressTime, _lastPressAt) = (e.Timestamp, at);
        if (second)
        {
            section.BeginRename();
            e.Handled = true;
        }
    }

    private void OnSectionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ControlSectionViewModel.Renaming))
            return;
        if (Section?.Renaming is not { } renaming)
        {
            RenameBox.IsVisible = false;
            return;
        }

        RenameBox.MaxLength = renaming.MaxLength;
        RenameBox.Text = renaming.Text;
        RenameBox.IsVisible = true;
        Dispatcher.UIThread.Post(() =>
        {
            if (!RenameBox.IsVisible)
                return;
            RenameBox.Focus();
            RenameBox.SelectAll();
        }, DispatcherPriority.Input);
    }

    private void OnRenameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            EndRenameBox(commit: true);
        else if (e.Key == Key.Escape)
            EndRenameBox(commit: false);
        else
            return;
        e.Handled = true;
    }

    private void EndRenameBox(bool commit)
    {
        if (Section is not { Renaming: { } renaming } section || !RenameBox.IsVisible)
            return;
        if (commit)
        {
            renaming.Text = RenameBox.Text ?? "";
            section.CommitRename();
        }
        else
        {
            section.CancelRename();
        }
        RenameBox.IsVisible = false;
    }
}
