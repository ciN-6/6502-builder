using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Screens;

/// <summary>What a <see cref="Notice"/> tells: the view turns it into colours and a mark.</summary>
public enum NoticeKind
{
    /// <summary>Good news, such as a tech unlocked or succeeded.</summary>
    News,

    /// <summary>Trouble: a refused command, a part burnt out.</summary>
    Trouble,

    /// <summary>A step taken back by an undo.</summary>
    Undone,

    /// <summary>A step made again by a redo.</summary>
    Redone,
}

/// <summary>
/// A message shown for a while, then gone on its own, such as "tech unlocked" or a refused command. A new
/// message replaces the one shown and gets its full time.
/// </summary>
public sealed partial class Notice : ObservableObject
{
    private readonly Localizer _localizer;
    private readonly TimeProvider _time;
    private readonly TimeSpan _duration;
    private readonly NoticeKind _defaultKind;
    private readonly SynchronizationContext? _context = SynchronizationContext.Current;
    private ITimer? _timer;

    /// <param name="defaultKind">The kind of a message shown without saying which.</param>
    public Notice(Localizer localizer, TimeProvider time, TimeSpan duration, NoticeKind defaultKind = NoticeKind.News)
    {
        _defaultKind = defaultKind;
        Kind = defaultKind;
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

    /// <summary>The kind of the message shown, or of the last one shown.</summary>
    [ObservableProperty]
    public partial NoticeKind Kind { get; private set; }

    public void Show(Message message, NoticeKind? kind = null)
    {
        Kind = kind ?? _defaultKind;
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
