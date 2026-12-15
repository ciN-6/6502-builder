using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Threading;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.View.Screens;

/// <summary>
/// The Console. Its code-behind keeps it scrolled to its last line as lines arrive, until the player scrolls up; it
/// follows again once the player scrolls back to the bottom.
/// </summary>
public sealed partial class ConsoleView : UserControl
{
    /// <summary>How close to the bottom, in device-independent pixels, still counts as at the bottom.</summary>
    private const double BottomSlack = 2;

    private ConsoleViewModel? _console;

    public ConsoleView()
    {
        InitializeComponent();
        Scroller.ScrollChanged += OnScrollChanged;
    }

    /// <summary>Whether it follows the last line: until the player scrolls up.</summary>
    public bool FollowsLastLine { get; private set; } = true;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_console is not null)
            _console.Lines.CollectionChanged -= OnLinesChanged;
        _console = DataContext as ConsoleViewModel;
        if (_console is not null)
            _console.Lines.CollectionChanged += OnLinesChanged;
        FollowsLastLine = true;
        ScrollToLastLine();
    }

    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (FollowsLastLine)
            ScrollToLastLine();
    }

    private void ScrollToLastLine() =>
        // Once the new lines are laid out, so that the extent has grown.
        Dispatcher.UIThread.Post(() =>
        {
            if (FollowsLastLine)
                Scroller.ScrollToEnd();
        }, DispatcherPriority.Background);

    private void OnScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        // Lines arriving only grow the extent and the view follows them down: only the player moves it up.
        if (Scroller.Offset.Y >= Scroller.Extent.Height - Scroller.Viewport.Height - BottomSlack)
            FollowsLastLine = true;
        else if (e.OffsetDelta.Y < 0)
            FollowsLastLine = false;
    }
}
