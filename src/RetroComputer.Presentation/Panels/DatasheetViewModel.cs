using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The Datasheet panel: one part the player knows, picked in the panel among the <see cref="KnownParts"/> (none is shown until
/// the player picks one). It shows what the game generates from the part's data, for every part: its name, its pinout, its pins
/// with their direction, its grades and what sets them apart; and under it, when the part's mod wrote one, the text in the
/// player's language (English when it has none), read again when the language or a named value changes.
/// </summary>
/// <remarks>The part shown is kept with the career; one whose mod vanished stays in the save but is no longer offered.</remarks>
public sealed partial class DatasheetViewModel : ObservableObject, IDisposable
{
    /// <summary>The name of the figure kind the generated pinout is drawn by, which <c>core</c> declares.</summary>
    public const string PinoutKind = "pinout";

    private readonly PartDatasheets? _datasheets;
    private readonly Localizer? _localizer;
    private readonly PartRegistry? _parts;
    private readonly KnownParts? _known;
    private readonly bool _sandbox;
    private readonly Dictionary<string, string> _names = new(StringComparer.Ordinal);
    private CareerSummary _career = new(
        0, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(), ImmutableSortedSet.Create<string>(StringComparer.Ordinal));
    private ImmutableArray<TopologyPart> _placed = [];
    private string? _leftShown;
    private string? _shownPart;
    private bool _stateChanged;
    private bool _read;
    private DatasheetGenerated? _generated;
    private ExplanationDocument? _document;

    /// <param name="datasheets">The written parts of the mods loaded; with none, no part has a written part, and no part is known.</param>
    /// <param name="known">Which parts the player knows; with none, none is offered.</param>
    /// <param name="parts">The parts, whose data the generated part is made of.</param>
    /// <param name="sandbox">Whether the career is the Sandbox's, where every part is known.</param>
    public DatasheetViewModel(PartDatasheets? datasheets = null, KnownParts? known = null, PartRegistry? parts = null, bool sandbox = false)
    {
        _datasheets = datasheets;
        _known = known;
        _parts = parts ?? datasheets?.Context.Parts;
        _sandbox = sandbox;
        if (datasheets is not null)
        {
            _localizer = datasheets.Context.Localizer;
            _localizer.LanguageChanged += OnLanguageChanged;
            datasheets.Context.Values.Changed += OnValueChanged;
        }
    }

    /// <summary>The parts the player may choose: those it knows, by name in the player's language.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<DatasheetChoice> Choices { get; private set; } = [];

    /// <summary>The id of the part shown, or <see langword="null"/> while none is.</summary>
    public string? PartId => _shownPart;

    /// <summary>
    /// The choice of the part shown, or <see langword="null"/> while none is; setting it is the player choosing in the panel,
    /// and setting it to <see langword="null"/> changes nothing.
    /// </summary>
    public DatasheetChoice? Shown
    {
        get => _shownPart is { } part ? Choices.FirstOrDefault(choice => choice.PartId == part) : null;
        set
        {
            if (value is not null)
                Choose(value.PartId);
        }
    }

    /// <summary>What the game generates from the part shown, in the player's language; <see langword="null"/> while none is shown.</summary>
    public DatasheetGenerated? Generated
    {
        get
        {
            Read();
            return _generated;
        }
    }

    /// <summary>
    /// The text the part's mod wrote, in the player's language or else in English; <see langword="null"/> when the part has none or
    /// none is shown.
    /// </summary>
    public ExplanationDocument? Document
    {
        get
        {
            Read();
            return _document;
        }
    }

    /// <summary>The player chooses the part to show, in the panel; a part not offered cannot be chosen: nothing changes.</summary>
    public void Choose(string partId)
    {
        ArgumentNullException.ThrowIfNull(partId);
        if (!Choices.Any(choice => choice.PartId == partId))
            return;
        if (partId != _shownPart)
            _stateChanged = true;
        Show(partId);
    }

    /// <summary>A saved career came back: the part its player left shown is shown again once it is offered.</summary>
    public void Restore(DatasheetPanelState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _leftShown = state.ShownPart;
        if (_shownPart is null && _leftShown is not null && Choices.Any(choice => choice.PartId == _leftShown))
            Show(_leftShown);
    }

    /// <summary>What to save with the career, if it changed since it was last taken.</summary>
    public bool TryTakeState([NotNullWhen(true)] out DatasheetPanelState? state)
    {
        state = _stateChanged ? new DatasheetPanelState(_shownPart ?? _leftShown) : null;
        _stateChanged = false;
        return state is not null;
    }

    /// <summary>The career's summary: its unlocked techs and its inventory change which parts are known.</summary>
    public void Update(CareerSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        if (ReferenceEquals(summary, _career))
            return;
        _career = summary;
        RefreshChoices();
    }

    /// <summary>The parts placed on the build on screen, which are known whatever the Shop sells.</summary>
    public void OnPartsPlaced(ImmutableArray<TopologyPart> parts)
    {
        if (_placed == parts)
            return;
        _placed = parts;
        RefreshChoices();
    }

    public void Dispose()
    {
        if (_localizer is not null)
            _localizer.LanguageChanged -= OnLanguageChanged;
        if (_datasheets is not null)
            _datasheets.Context.Values.Changed -= OnValueChanged;
    }

    private void Show(string partId)
    {
        _leftShown = null;
        if (_shownPart == partId)
            return;
        _shownPart = partId;
        Invalidate();
        OnPropertyChanged(nameof(PartId));
        OnPropertyChanged(nameof(Shown));
    }

    /// <summary>Makes the choices again, by name, from the parts known; the part left shown comes back once it is offered.</summary>
    private void RefreshChoices()
    {
        if (_known is null || _parts is null || _localizer is null)
            return;

        var ids = _known.Of(_career, _placed.Where(part => part.Standing != PartStanding.Ghost).Select(part => part.Part.PartId), _sandbox);
        Choices =
        [
            .. ids
                .Select(id => new DatasheetChoice(id, NameOf(id)))
                .OrderBy(choice => choice.Name, StringComparer.Create(_localizer.Culture, ignoreCase: true))
                .ThenBy(choice => choice.PartId, StringComparer.Ordinal),
        ];

        if (_shownPart is null && _leftShown is not null && ids.Contains(_leftShown))
            Show(_leftShown);
        else
            OnPropertyChanged(nameof(Shown));
    }

    private string NameOf(string partId) =>
        _parts!.TryGet(partId, out var part) ? _localizer![part.Data.NameKey] : partId;

    private void Read()
    {
        if (_read)
            return;
        _read = true;
        _generated = null;
        _document = null;
        if (_shownPart is not { } id || _parts is null || _localizer is null || !_parts.TryGet(id, out var part))
            return;

        _generated = DatasheetGenerated.Of(part.Data, _datasheets!.Context);
        _document = _datasheets.Document(id);
    }

    private void Invalidate()
    {
        _read = false;
        OnPropertyChanged(nameof(Generated));
        OnPropertyChanged(nameof(Document));
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        RefreshChoices();
        Invalidate();
    }

    private void OnValueChanged(object? sender, NamedValueChangedEventArgs e) => Invalidate();
}

/// <summary>A part the player may choose in the Datasheet.</summary>
/// <param name="PartId">The part's id: <c>core.w65c02s</c>.</param>
/// <param name="Name">Its name in the player's language.</param>
public sealed record DatasheetChoice(string PartId, string Name);
