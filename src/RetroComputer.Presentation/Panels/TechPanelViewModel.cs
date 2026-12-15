using System.Collections.Immutable;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Explanations;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The Tech panel: the explanation of the current tech, the last one unlocked unless the Tech tree chooses
/// another, read again when the language or a named value changes. Hovering one of its references highlights
/// the part or the pin it points at, on the workbench and in the Inventory.
/// </summary>
/// <remarks>
/// Under the explanation, the hints of a tech whose validations do not succeed yet (one of them has no record): each
/// time the player asks, the game says again what the judges saw, and from the second time on the next written pointer
/// shows, up to the last. What was shown stays for the tech, for as long as the career is shown; nothing is saved.
/// </remarks>
public sealed partial class TechPanelViewModel : ObservableObject, IDisposable
{
    private readonly TechExplanations? _explanations;
    private readonly Action<ReferenceTarget?>? _highlight;
    private readonly TechHints? _hints;
    private readonly ViewChannels? _channels;
    private readonly Dictionary<string, HintProgress> _progress = new(StringComparer.Ordinal);
    private ImmutableSortedDictionary<RecordId, double> _records = ImmutableSortedDictionary.Create<RecordId, double>(RecordId.Comparer);
    private TechExplanation? _explanation;
    private ExplanationDocument? _hintDocument;
    private bool _hintsRead;

    /// <param name="explanations">The explanations of the mods loaded; with none, the panel shows none.</param>
    /// <param name="highlight">Highlights what a hovered reference points at, or nothing; nothing unless given.</param>
    /// <param name="techs">The techs, whose data lists their hints; with none, no hint is offered.</param>
    /// <param name="channels">Where a hint is asked for; with none, no hint is offered.</param>
    public TechPanelViewModel(
        TechExplanations? explanations, Action<ReferenceTarget?>? highlight = null, TechTree? techs = null, ILogicChannels? channels = null)
    {
        _explanations = explanations;
        _highlight = highlight;
        if (explanations is not null && techs is not null && channels is not null)
        {
            _hints = new TechHints(techs, explanations.Context);
            _channels = ViewChannels.Of(channels);
            explanations.Context.Localizer.LanguageChanged += OnHintTextsChanged;
            explanations.Context.Values.Changed += OnHintValuesChanged;
        }
    }

    /// <summary>The tech explained, or <see langword="null"/> before any tech unlocks.</summary>
    public string? TechId => _explanation?.TechId;

    /// <summary>Its explanation in the player's language, notified again when it is read again.</summary>
    public ExplanationDocument? Document => _explanation?.Document;

    /// <summary>The reference under the pointer, if any.</summary>
    [ObservableProperty]
    public partial ReferenceTarget? Hovered { get; private set; }

    /// <summary>
    /// Whether the panel offers hints on the tech shown: it has validations or pointers, and either its validations do not
    /// succeed yet or hints were already shown for it.
    /// </summary>
    public bool HasHints => TechId is { } tech && _hints is not null && Offers(tech) && (!Succeeds(tech) || Progress(tech).Asked > 0);

    /// <summary>Whether the player may ask for a hint on the tech shown: its validations do not succeed yet.</summary>
    public bool CanAskHint => TechId is { } tech && _hints is not null && Offers(tech) && !Succeeds(tech);

    /// <summary>How many written pointers of the tech shown are shown, out of <see cref="PointerCount"/>.</summary>
    public int PointersShown => TechId is { } tech && _hints is not null ? Math.Min(Math.Max(Progress(tech).Asked - 1, 0), PointerCount) : 0;

    /// <summary>How many written pointers the tech shown has.</summary>
    public int PointerCount => TechId is { } tech && _hints is not null ? _hints.PointersOf(tech).Count : 0;

    /// <summary>
    /// The hints shown for the tech shown, in the player's language, a paragraph each: what each judge saw, then the
    /// pointers shown so far. <see langword="null"/> before any was asked for; read again when the language or a named
    /// value changes.
    /// </summary>
    public ExplanationDocument? Hints
    {
        get
        {
            if (!_hintsRead)
            {
                _hintDocument = ReadHints();
                _hintsRead = true;
            }
            return _hintDocument;
        }
    }

    /// <summary>A tech unlocked: its explanation is shown.</summary>
    public void OnTechUnlocked(string techId) => Show(techId);

    /// <summary>
    /// The career's summary: its records say which techs' validations succeed. While no tech is shown, as when a career
    /// comes back with techs already unlocked, the last one unlocked in the tree's order is shown.
    /// </summary>
    public void Update(CareerSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        if (!ReferenceEquals(summary.Records, _records))
        {
            _records = summary.Records;
            HintsChanged(textsToo: false);
        }

        if (_explanation is not null || _explanations is null)
            return;

        string? last = null;
        foreach (var tech in _explanations.Techs)
        {
            if (summary.UnlockedTechs.Contains(tech))
                last = tech;
        }

        if (last is not null)
            Show(last);
    }

    /// <summary>Shows the explanation of <paramref name="techId"/>, as the Tech tree does when the player picks a tech.</summary>
    public void Show(string techId)
    {
        ArgumentNullException.ThrowIfNull(techId);
        if (_explanations is null || _explanation?.TechId == techId)
            return;

        Release();
        _explanation = new TechExplanation(_explanations, techId);
        _explanation.PropertyChanged += OnExplanationChanged;
        OnPropertyChanged(nameof(TechId));
        OnPropertyChanged(nameof(Document));
        HintsChanged(textsToo: true);
    }

    /// <summary>The pointer over a reference of the explanation, or over none.</summary>
    public void Hover(ReferenceTarget? target)
    {
        if (Hovered == target)
            return;
        Hovered = target;
        _highlight?.Invoke(target);
    }

    /// <summary>
    /// Asks for a hint on the tech shown: the game says again what its judges saw, and from the second time on the next
    /// written pointer shows, up to the last.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanAskHint))]
    private void AskHint()
    {
        if (TechId is not { } tech || !CanAskHint)
            return;
        var progress = Progress(tech);
        progress.Asked = Math.Min(progress.Asked + 1, PointerCount + 1);
        _channels!.Send(id => new AskHint(id, tech));
        HintsChanged(textsToo: true);
    }

    /// <summary>The game's answer to a hint: what the judges of the tech's validations saw, shown at the head of its hints.</summary>
    public void OnHintGiven(HintGiven given)
    {
        ArgumentNullException.ThrowIfNull(given);
        if (_hints is null)
            return;
        Progress(given.TechId).Seen = given.Seen;
        if (given.TechId == TechId)
            HintsChanged(textsToo: true);
    }

    public void Dispose()
    {
        Release();
        if (_hints is not null)
        {
            _hints.Context.Localizer.LanguageChanged -= OnHintTextsChanged;
            _hints.Context.Values.Changed -= OnHintValuesChanged;
        }
    }

    /// <summary>Whether the tech has anything to hint: validations a judge watches, or written pointers.</summary>
    private bool Offers(string techId) => _hints!.ValidationsOf(techId).Count > 0 || _hints.PointersOf(techId).Count > 0;

    /// <summary>Whether every validation of the tech has a record: each completed a streak.</summary>
    private bool Succeeds(string techId)
    {
        var validations = _hints!.ValidationsOf(techId);
        if (validations.Count == 0)
            return false;
        foreach (var validation in validations)
        {
            if (!_records.Keys.Any(record => record.Validation == validation))
                return false;
        }
        return true;
    }

    private HintProgress Progress(string techId)
    {
        if (!_progress.TryGetValue(techId, out var progress))
            _progress[techId] = progress = new HintProgress();
        return progress;
    }

    private ExplanationDocument? ReadHints()
    {
        if (TechId is not { } tech || _hints is null || !_progress.TryGetValue(tech, out var progress) || progress.Asked == 0)
            return null;

        var blocks = new List<ExplanationBlock>();
        foreach (var seen in progress.Seen ?? [])
            blocks.Add(_hints.Seen(seen));
        var pointers = _hints.PointersOf(tech);
        for (var index = 0; index < PointersShown; index++)
            blocks.Add(_hints.Pointer(pointers[index]));
        return new ExplanationDocument(blocks);
    }

    /// <summary>Tells what the hints depend on changed; their texts too when <paramref name="textsToo"/>, or when they are shown.</summary>
    private void HintsChanged(bool textsToo)
    {
        OnPropertyChanged(nameof(HasHints));
        OnPropertyChanged(nameof(CanAskHint));
        OnPropertyChanged(nameof(PointersShown));
        OnPropertyChanged(nameof(PointerCount));
        AskHintCommand.NotifyCanExecuteChanged();
        if (textsToo)
            InvalidateHints();
    }

    private void InvalidateHints()
    {
        var shown = _hintsRead && _hintDocument is not null;
        _hintsRead = false;
        _hintDocument = null;
        if (shown || Hints is not null)
            OnPropertyChanged(nameof(Hints));
    }

    private void OnHintTextsChanged(object? sender, EventArgs e) => InvalidateHints();

    private void OnHintValuesChanged(object? sender, NamedValueChangedEventArgs e) => InvalidateHints();

    private void Release()
    {
        if (_explanation is null)
            return;
        _explanation.PropertyChanged -= OnExplanationChanged;
        _explanation.Dispose();
        _explanation = null;
    }

    private void OnExplanationChanged(object? sender, PropertyChangedEventArgs e) => OnPropertyChanged(nameof(Document));

    /// <summary>The hints of one tech: how many times the player asked, and what the judges last said they saw.</summary>
    private sealed class HintProgress
    {
        public int Asked { get; set; }

        public IReadOnlyList<WhatTheJudgeSaw>? Seen { get; set; }
    }
}
