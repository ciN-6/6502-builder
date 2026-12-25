using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Screens;

/// <summary>
/// The achieved simulation speed, which the top bar shows ("×0.7") while the computer cannot keep the speed asked
/// for. It is smoothed so that it does not blink: it shows once the speed has stayed short for <see cref="Delay"/>,
/// and goes once the speed has been held again for as long.
/// </summary>
public sealed partial class AchievedSpeedViewModel : ObservableObject
{
    /// <summary>How long the speed stays short before it is shown, and is held before it goes.</summary>
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(2);

    /// <summary>
    /// The most one snapshot counts for: a longer gap, as while the window is minimised, says nothing of the time in
    /// between.
    /// </summary>
    private static readonly TimeSpan LongestStep = TimeSpan.FromMilliseconds(250);

    /// <summary>The time over which the number shown follows the speed, about.</summary>
    private static readonly TimeSpan Smoothing = TimeSpan.FromSeconds(1);

    /// <summary>The share of the speed asked for below which it is short: at or above it, one decimal reads as held.</summary>
    private const double Held = 0.95;

    private readonly Localizer _localizer;
    private readonly TimeProvider _time;
    private long _lastSnapshot;
    private TimeSpan _against;
    private double _speed;
    private double _shown;

    internal AchievedSpeedViewModel(Localizer localizer, TimeProvider time)
    {
        _localizer = localizer;
        _time = time;
    }

    /// <summary>What the top bar shows, or null while the speed asked for is held or nothing runs.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShown))]
    public partial MessageText? Text { get; private set; }

    public bool IsShown => Text is not null;

    internal void OnSnapshot(Snapshot snapshot)
    {
        var now = _time.GetTimestamp();
        var step = _time.GetElapsedTime(_lastSnapshot, now);
        _lastSnapshot = now;
        if (step > LongestStep)
            step = LongestStep;

        if (!snapshot.IsRunning)
        {
            _against = TimeSpan.Zero;
            _speed = 0;
            Hide();
            return;
        }

        // 0 until the logic thread has measured a first speed since the power came on.
        if (snapshot.AchievedSpeed <= 0)
            return;

        var isShort = snapshot.AchievedSpeed < snapshot.TargetSpeed * Held;
        if (isShort)
        {
            var share = Math.Min(1, step / Smoothing);
            _speed = _speed == 0 ? snapshot.AchievedSpeed : _speed + (snapshot.AchievedSpeed - _speed) * share;
        }

        // The time spent, without a break, against what is shown now: short while nothing is, held while the speed is.
        _against = isShort != IsShown ? _against + step : TimeSpan.Zero;
        if (_against >= Delay)
        {
            _against = TimeSpan.Zero;
            if (IsShown)
                Hide();
            else
                Show();
        }
        else if (IsShown)
        {
            Show();
        }

        if (!isShort && !IsShown)
            _speed = 0;
    }

    private void Show()
    {
        // Two decimals below 0.1, which one would round to nothing.
        var decimals = _speed < 0.1 ? 2 : 1;
        var speed = Math.Round(_speed, decimals);
        if (IsShown && speed == _shown)
            return;

        _shown = speed;
        Text?.Dispose();
        Text = new MessageText(
            _localizer, new Message("core.ui.career.achieved-speed", MessageArgument.Number("speed", speed, decimals)));
    }

    private void Hide()
    {
        Text?.Dispose();
        Text = null;
    }
}
