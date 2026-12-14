using CommunityToolkit.Mvvm.ComponentModel;

namespace RetroComputer.Presentation.Localization;

/// <summary>
/// The text of a <see cref="Message"/> in the current language, for a view model to expose: it is
/// formatted again, and <see cref="Text"/> notified, whenever the language changes. Dispose it when
/// the message is no longer shown, so the <see cref="Localizer"/> stops holding it.
/// </summary>
public sealed class MessageText : ObservableObject, IDisposable
{
    private readonly Localizer _localizer;

    public MessageText(Localizer localizer, Message message)
    {
        _localizer = localizer;
        Message = message;
        _localizer.LanguageChanged += OnLanguageChanged;
    }

    public Message Message { get; }

    public string Text => _localizer.Format(Message);

    public void Dispose() => _localizer.LanguageChanged -= OnLanguageChanged;

    private void OnLanguageChanged(object? sender, EventArgs e) => OnPropertyChanged(nameof(Text));
}
