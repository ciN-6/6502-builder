using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Screens;

/// <summary>
/// A message shown for a while, then gone on its own, such as "tech unlocked" or a refused command. A new
/// message replaces the one shown and gets its full time.
/// </summary>
public sealed partial class Notice : ObservableObject
{
    private readonly Localizer _localizer;
    private readonly TimeProvider _time;
    private readonly TimeSpan _duration;
    private readonly SynchronizationContext? _context = SynchronizationContext.Current;
    private ITimer? _timer;

    public Notice(Localizer localizer, TimeProvider time, TimeSpan duration)
    {
        _localizer = localizer;
        _time = time;
        _duration = duration;
    }

    /// <summary>Raised when the message shown goes, on its own or by <see cref="Hide()"/>; not when a new message replaces it.</summary>
    public event EventHandler? Hidden;

    /// <summary>The message shown, or null when there is none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShown))]
    public partial MessageText? Text { get; private set; }

    public bool IsShown => Text is not null;

    public void Show(Message message)
    {
        _timer?.Dispose();
        Text?.Dispose();
        Text = new MessageText(_localizer, message);
        var shown = Text;
        _timer = _time.CreateTimer(_ => OnUiThread(() => Hide(shown)), null, _duration, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Hides the message shown, if any, before its time.</summary>
    public void Hide()
    {
        if (Text is { } shown)
            Hide(shown);
    }

    private void Hide(MessageText shown)
    {
        if (Text != shown)
            return;

        shown.Dispose();
        Text = null;
        Hidden?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The timer fires on a pool thread: the view's bindings expect the thread that made the notice.</summary>
    private void OnUiThread(Action action)
    {
        if (_context is null || SynchronizationContext.Current == _context)
            action();
        else
            _context.Post(_ => action(), null);
    }
}
