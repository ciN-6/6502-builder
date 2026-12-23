using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Game;
using RetroComputer.Modding;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The Datasheet panel of one part: there is at most one for each part (see <see cref="DatasheetsViewModel"/>). It shows what the
/// game generates from the part's data, for every part: its name, its pinout, its pins with their direction, its grades and what
/// sets them apart; and under it, when the part's mod wrote one, the text in the player's language (English when it has none),
/// read again when the language or a named value changes.
/// </summary>
public sealed partial class DatasheetViewModel : ObservableObject, IDisposable
{
    /// <summary>The name of the figure kind the generated pinout is drawn by, which <c>core</c> declares.</summary>
    public const string PinoutKind = "pinout";

    private readonly PartDatasheets _datasheets;
    private readonly Localizer _localizer;
    private readonly PartRegistry _parts;
    private bool _read;
    private DatasheetGenerated? _generated;
    private ExplanationDocument? _document;

    /// <param name="partId">The part whose datasheet it shows.</param>
    /// <param name="datasheets">The written parts of the mods loaded.</param>
    /// <param name="parts">The parts, whose data the generated part is made of.</param>
    public DatasheetViewModel(string partId, PartDatasheets datasheets, PartRegistry parts)
    {
        PartId = partId;
        _datasheets = datasheets;
        _parts = parts;
        _localizer = datasheets.Context.Localizer;
        _localizer.LanguageChanged += OnLanguageChanged;
        datasheets.Context.Values.Changed += OnValueChanged;
    }

    /// <summary>The id of the part shown.</summary>
    public string PartId { get; }

    /// <summary>What the game generates from the part, in the player's language; <see langword="null"/> when no mod gives the part any more.</summary>
    public DatasheetGenerated? Generated
    {
        get
        {
            Read();
            return _generated;
        }
    }

    /// <summary>The text the part's mod wrote, in the player's language or else in English; <see langword="null"/> when the part has none.</summary>
    public ExplanationDocument? Document
    {
        get
        {
            Read();
            return _document;
        }
    }

    public void Dispose()
    {
        _localizer.LanguageChanged -= OnLanguageChanged;
        _datasheets.Context.Values.Changed -= OnValueChanged;
    }

    private void Read()
    {
        if (_read)
            return;
        _read = true;
        _generated = null;
        _document = null;
        if (!_parts.TryGet(PartId, out var part))
            return;

        _generated = DatasheetGenerated.Of(part.Data, _datasheets.Context);
        _document = _datasheets.Document(PartId);
    }

    private void Invalidate()
    {
        _read = false;
        OnPropertyChanged(nameof(Generated));
        OnPropertyChanged(nameof(Document));
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => Invalidate();

    private void OnValueChanged(object? sender, NamedValueChangedEventArgs e) => Invalidate();
}
