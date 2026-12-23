using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace RetroComputer.View.Screens;

/// <summary>
/// The tab of a panel. When the panel is highlighted (<see cref="BlinkCount"/> grows) it takes the class <c>blink</c>
/// again, which plays the blinking animation of the drawer's styles once: the view model keeps no timer.
/// </summary>
public sealed class PanelTab : Border
{
    public static readonly StyledProperty<int> BlinkCountProperty = AvaloniaProperty.Register<PanelTab, int>(nameof(BlinkCount));

    /// <summary>How many times the panel was highlighted.</summary>
    public int BlinkCount
    {
        get => GetValue(BlinkCountProperty);
        set => SetValue(BlinkCountProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(Border);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != BlinkCountProperty || change.GetNewValue<int>() <= change.GetOldValue<int>())
            return;

        // Off now, on at the next turn of the dispatcher, so the animation starts again if it was still on.
        Classes.Set("blink", false);
        Dispatcher.UIThread.Post(() => Classes.Set("blink", true));
    }
}
