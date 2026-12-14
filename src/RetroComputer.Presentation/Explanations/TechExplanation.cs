using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Modding;

namespace RetroComputer.Presentation.Explanations;

/// <summary>
/// The explanation of one tech as a panel shows it: read when first shown, then read again, and
/// <see cref="Document"/> notified, only when the language changes or a named value changes; never per
/// frame. Dispose it when it is no longer shown, so the localizer and the values stop holding it.
/// </summary>
public sealed class TechExplanation : ObservableObject, IDisposable
{
    private readonly TechExplanations _explanations;
    private ExplanationDocument? _document;
    private bool _read;

    public TechExplanation(TechExplanations explanations, string techId)
    {
        ArgumentNullException.ThrowIfNull(explanations);
        ArgumentNullException.ThrowIfNull(techId);
        _explanations = explanations;
        TechId = techId;
        explanations.Context.Localizer.LanguageChanged += OnLanguageChanged;
        explanations.Context.Values.Changed += OnValueChanged;
    }

    /// <summary>The tech explained.</summary>
    public string TechId { get; }

    /// <summary>The document, read in the current language; <see langword="null"/> for a tech with no explanation.</summary>
    public ExplanationDocument? Document
    {
        get
        {
            if (!_read)
            {
                _document = _explanations.Document(TechId);
                _read = true;
            }
            return _document;
        }
    }

    public void Dispose()
    {
        _explanations.Context.Localizer.LanguageChanged -= OnLanguageChanged;
        _explanations.Context.Values.Changed -= OnValueChanged;
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => Invalidate();

    private void OnValueChanged(object? sender, NamedValueChangedEventArgs e) => Invalidate();

    private void Invalidate()
    {
        _read = false;
        _document = null;
        OnPropertyChanged(nameof(Document));
    }
}
