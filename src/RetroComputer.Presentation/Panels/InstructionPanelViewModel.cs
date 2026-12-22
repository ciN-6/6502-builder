using System.Collections.Immutable;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Explanations;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The Instruction panel: the explanation of the tech the player chose among those unlocked, in the panel or in the Tech
/// tree, read again when the language or a named value changes. Nothing but the player changes it: a new career shows its
/// first tech, a saved one the tech the player left, and a tech unlocked is only marked as new until the player opens it.
/// Hovering one of its references highlights the part or the pin it points at, on the workbench and in the Inventory.
/// It also shows how far the player is with that tech: the current trial of each of its success conditions still unmet, a mark
/// and the record's values, no trial, on each one met, and its parts to place. A succeeded tech is marked in the list of choices.
/// </summary>
/// <remarks>
/// Under the explanation, the hints of a tech with validations or pointers, succeeded or not: each
/// time the player asks, the game says again what the judges saw, and from the second time on the next written pointer
/// shows, up to the last. What was shown stays for the tech, for as long as the career is shown, and is not saved; once
/// a tech succeeded, what its judges saw is no longer shown, the pointers already shown are.
/// </remarks>
public sealed partial class InstructionPanelViewModel : ObservableObject, IDisposable
{
    private readonly TechExplanations? _explanations;
    private readonly Action<ReferenceTarget?>? _highlight;
    private readonly TechHints? _hints;
    private readonly ViewChannels? _channels;
    private readonly TechTree? _techs;
    private readonly Dictionary<string, HintProgress> _progress = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ImmutableSortedSet<int>> _openSections = new(StringComparer.Ordinal);
    private readonly HashSet<string> _unlocked = new(StringComparer.Ordinal);
    private ImmutableSortedSet<string>? _summaryUnlocked;
    private CareerSummary? _summary;
    private string? _leftShown;
    private bool _stateChanged;
    private ImmutableSortedDictionary<string, TechRecords> _records = ImmutableSortedDictionary.Create<string, TechRecords>(StringComparer.Ordinal);
    private int _metConditions;
    private TechExplanation? _explanation;
    private ExplanationDocument? _hintDocument;
    private bool _hintsRead;

    /// <summary>The trial of every validation as last told, so a tech just chosen shows its own at once.</summary>
    private readonly Dictionary<string, int> _trials = new(StringComparer.Ordinal);
    private ImmutableArray<TopologyPart> _placed = [];
    private Topology? _topology;

    private static readonly IReadOnlyDictionary<IFigure, IReadOnlyDictionary<int, PinState>> NoPinStates =
        new Dictionary<IFigure, IReadOnlyDictionary<int, PinState>>(ReferenceEqualityComparer.Instance);

    /// <param name="explanations">The explanations of the mods loaded; with none, the panel shows none.</param>
    /// <param name="highlight">Highlights what a hovered reference points at, or nothing; nothing unless given.</param>
    /// <param name="techs">The techs, whose data lists their names and hints; with none, no hint is offered and the choices are named by id.</param>
    /// <param name="channels">Where a hint is asked for; with none, no hint is offered.</param>
    public InstructionPanelViewModel(
        TechExplanations? explanations, Action<ReferenceTarget?>? highlight = null, TechTree? techs = null, ILogicChannels? channels = null)
    {
        _explanations = explanations;
        _highlight = highlight;
        _techs = techs;
        if (explanations is not null)
            explanations.Context.Localizer.LanguageChanged += OnLanguageChanged;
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

    /// <summary>
    /// How the pins each figure of the explanation shown tracks stand on the main build against the expected connections of
    /// the tech shown, by figure. A figure that tracks no pin, a tech that declares nothing, a build not seen yet: no entry,
    /// which the view draws as <see cref="PinState.Pending"/>. Replaced, and notified, only when a state changes: never per frame.
    /// </summary>
    public IReadOnlyDictionary<IFigure, IReadOnlyDictionary<int, PinState>> PinStates { get; private set; } = NoPinStates;

    /// <summary>How many Sections the explanation shown has: its level-2 headings; 0 while none is shown.</summary>
    public int SectionCount => Document?.Blocks.Count(block => block is Heading { Level: 2 }) ?? 0;

    /// <summary>
    /// The ranks (among the level-2 headings, 0-based) of the open Sections of the tech shown. A tech never shown has its
    /// first Section open; ranks the explanation no longer has are left out. Notified when it changes, the tech shown included.
    /// </summary>
    public ImmutableSortedSet<int> OpenSections
    {
        get
        {
            if (TechId is not { } tech)
                return ImmutableSortedSet<int>.Empty;
            var count = SectionCount;
            var ranks = _openSections.TryGetValue(tech, out var kept) ? kept : DefaultOpen;
            return ranks.Where(rank => rank >= 0 && rank < count).ToImmutableSortedSet();
        }
    }

    private static readonly ImmutableSortedSet<int> DefaultOpen = ImmutableSortedSet.Create(0);

    /// <summary>
    /// The player opens or closes a Section of the tech shown, by rank; no other Section changes. A rank the explanation
    /// does not have changes nothing.
    /// </summary>
    public void SetSectionOpen(int rank, bool open)
    {
        if (TechId is not { } tech || rank < 0 || rank >= SectionCount)
            return;
        var before = _openSections.TryGetValue(tech, out var kept) ? kept : DefaultOpen;
        var after = open ? before.Add(rank) : before.Remove(rank);
        if (_openSections.ContainsKey(tech) && after.SetEquals(before))
            return;
        _openSections[tech] = after;
        _stateChanged = true;
        OnPropertyChanged(nameof(OpenSections));
    }

    /// <summary>The techs the player may choose to explain: those unlocked, in the tree's order, named in the player's language.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<InstructionChoice> Choices { get; private set; } = [];

    /// <summary>
    /// The choice of the tech shown, or <see langword="null"/>; setting it is the player choosing in the panel, and
    /// setting it to <see langword="null"/> changes nothing.
    /// </summary>
    public InstructionChoice? Shown
    {
        get => TechId is { } tech ? Choices.FirstOrDefault(choice => choice.TechId == tech) : null;
        set
        {
            if (value is not null)
                Choose(value.TechId);
        }
    }

    /// <summary>The techs unlocked that the player has not opened yet, marked as new in the choices and in the Tech tree.</summary>
    [ObservableProperty]
    public partial ImmutableSortedSet<string> NewTechs { get; private set; } = ImmutableSortedSet.Create<string>(StringComparer.Ordinal);

    /// <summary>The current trial of each validation of the tech shown, in the order the tech lists them, and of no other tech's.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProgress))]
    public partial IReadOnlyList<TrialProgressViewModel> Trials { get; private set; } = [];

    /// <summary>The parts to place of the tech shown, in the order it lists them, counted on the main build.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProgress))]
    [NotifyPropertyChangedFor(nameof(HasPartsToPlace))]
    public partial IReadOnlyList<PartToPlaceViewModel> PartsToPlace { get; private set; } = [];

    /// <summary>Whether the tech shown has parts to place: the button that buys what the main build lacks is offered.</summary>
    public bool HasPartsToPlace => PartsToPlace.Count > 0;

    /// <summary>
    /// Whether the main build and the inventory, at any grade, hold fewer copies of some part to place than the tech asks:
    /// there is something to buy.
    /// </summary>
    public bool CanBuyMissingParts =>
        _summary is { } summary && PartsToPlace.Any(part => part.Expected - part.Placed - summary.Copies(part.PartId) > 0);

    /// <summary>
    /// Buys in one go what the main build lacks of the tech's parts to place, at the lowest grade on sale: the logic thread
    /// decides, all or nothing, and a refusal comes back as a <see cref="Rejected"/> event.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanBuyMissingParts))]
    private void BuyMissingParts()
    {
        if (TechId is not { } tech || _channels is null || !CanBuyMissingParts)
            return;
        _channels.Send(id => new BuyMissingParts(id, tech));
    }

    /// <summary>Whether the tech shown has any progress to show: a validation or parts to place.</summary>
    public bool HasProgress => Trials.Count > 0 || PartsToPlace.Count > 0;

    /// <summary>The reference under the pointer, if any.</summary>
    [ObservableProperty]
    public partial ReferenceTarget? Hovered { get; private set; }

    /// <summary>
    /// Whether the panel offers hints on the tech shown: it has validations or pointers. A succeeded tech keeps them, since
    /// its build may stop working later.
    /// </summary>
    public bool HasHints => TechId is { } tech && _hints is not null && Offers(tech);

    /// <summary>Whether the player may ask for a hint on the tech shown: the panel offers hints on it.</summary>
    public bool CanAskHint => HasHints;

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

    /// <summary>A tech unlocked: it may be chosen, and is marked as new unless it is the one shown.</summary>
    public void OnTechUnlocked(string techId)
    {
        ArgumentNullException.ThrowIfNull(techId);
        if (_unlocked.Add(techId))
            RefreshChoices();
        if (techId != TechId)
            Mark(NewTechs.Add(techId));
    }

    /// <summary>
    /// A saved career came back: the tech its player left shown is shown again, and the techs not opened yet are marked.
    /// The career's summary may come before or after.
    /// </summary>
    public void Restore(InstructionPanelState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _leftShown = state.ShownTech;
        if (_leftShown is not null && CanShow(_leftShown))
            Show(_leftShown);
        NewTechs = NewTechs.Union(state.NewTechs);
        if (state.OpenSections is { } open)
        {
            foreach (var (tech, ranks) in open)
                _openSections[tech] = ImmutableSortedSet.CreateRange(ranks);
            OnPropertyChanged(nameof(OpenSections));
        }
    }

    /// <summary>What to save with the career, if it changed since it was last taken.</summary>
    public bool TryTakeState([NotNullWhen(true)] out InstructionPanelState? state)
    {
        state = _stateChanged ? new InstructionPanelState(
            TechId ?? _leftShown, [.. NewTechs],
            _openSections.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<int>)[.. pair.Value], StringComparer.Ordinal)) : null;
        _stateChanged = false;
        return state is not null;
    }

    /// <summary>
    /// The career's summary: its techs unlocked may be chosen, and its records say which techs' success conditions are met. While
    /// no tech is shown, the one the player left is, or the first one unlocked in the tree's order if there is none or if
    /// no mod gives it any more.
    /// </summary>
    public void Update(CareerSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        if (!ReferenceEquals(summary.Inventory, _summary?.Inventory))
        {
            _summary = summary;
            BuyMissingPartsCommand.NotifyCanExecuteChanged();
        }
        if (!ReferenceEquals(summary.Records, _records))
        {
            _records = summary.Records;
            RefreshRecords();
        }

        if (!ReferenceEquals(summary.UnlockedTechs, _summaryUnlocked))
        {
            _summaryUnlocked = summary.UnlockedTechs;
            var count = _unlocked.Count;
            _unlocked.UnionWith(summary.UnlockedTechs);
            if (_unlocked.Count != count)
                RefreshChoices();
        }

        if (_explanation is not null || _explanations is null)
            return;

        if ((_leftShown is not null && CanShow(_leftShown) ? _leftShown : _explanations.Techs.FirstOrDefault(_unlocked.Contains)) is { } shown)
        {
            Show(shown);
            Mark(NewTechs.Remove(shown));
        }
    }

    /// <summary>The trials of a snapshot: those of the tech shown grow, or empty when they break.</summary>
    public void OnTrials(ReadOnlySpan<TrialState> trials)
    {
        foreach (var trial in trials)
            _trials[trial.ValidationId] = trial.Progress;
        foreach (var shown in Trials)
            shown.Progress = _trials.GetValueOrDefault(shown.ValidationId);
    }

    /// <summary>The parts placed on the main build, which the parts to place are counted on; nothing to do while they are the same.</summary>
    public void OnPartsPlaced(ImmutableArray<TopologyPart> parts)
    {
        if (_placed == parts)
            return;
        _placed = parts;
        foreach (var part in PartsToPlace)
            part.Placed = CountPlaced(part.PartId);
        BuyMissingPartsCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// The main build's Topology, told with each snapshot: the pin states of the figures are decided again only when it is a new
    /// one (a Topology is shared by reference until the build changes).
    /// </summary>
    public void OnTopology(Topology topology)
    {
        ArgumentNullException.ThrowIfNull(topology);
        if (ReferenceEquals(_topology, topology))
            return;
        _topology = topology;
        if (RefreshPinStates())
            OnPropertyChanged(nameof(PinStates));
    }

    /// <summary>
    /// Decides the pin states of the figures of the explanation shown again, from the last Topology and the expected
    /// connections of the tech shown; whether they changed.
    /// </summary>
    private bool RefreshPinStates()
    {
        var states = NoPinStates;
        if (_topology is { } topology && _techs is not null && TechId is { } techId && _techs.TryGet(techId, out var tech)
            && tech.ExpectedConnections is { } expected && Document is { } document)
        {
            var computed = new Dictionary<IFigure, IReadOnlyDictionary<int, PinState>>(ReferenceEqualityComparer.Instance);
            foreach (var figure in FiguresOf(document.Blocks))
            {
                if (figure.TrackedPartId is { } partId && figure.TrackedPins.Count > 0)
                    computed[figure] = ExpectedConnectionsEvaluator.Evaluate(expected, topology, partId, figure.TrackedPins);
            }
            if (computed.Count > 0)
                states = computed;
        }

        if (SamePinStates(states, PinStates))
            return false;
        PinStates = states;
        return true;
    }

    private static IEnumerable<IFigure> FiguresOf(IEnumerable<ExplanationBlock> blocks)
    {
        foreach (var block in blocks)
        {
            if (block is Figure figure)
                yield return figure.Drawing;
            else if (block is ExplanationList list)
            {
                foreach (var item in list.Items)
                {
                    foreach (var nested in FiguresOf(item.Blocks))
                        yield return nested;
                }
            }
        }
    }

    private static bool SamePinStates(
        IReadOnlyDictionary<IFigure, IReadOnlyDictionary<int, PinState>> a, IReadOnlyDictionary<IFigure, IReadOnlyDictionary<int, PinState>> b)
    {
        if (a.Count != b.Count)
            return false;
        foreach (var (figure, states) in a)
        {
            if (!b.TryGetValue(figure, out var other) || states.Count != other.Count)
                return false;
            foreach (var (pin, state) in states)
            {
                if (!other.TryGetValue(pin, out var otherState) || otherState != state)
                    return false;
            }
        }
        return true;
    }

    /// <summary>How many copies of a part the main build holds, wherever they sit, ghost parts and pending parts aside.</summary>
    private int CountPlaced(string partId) =>
        _placed.Count(part => part.Standing == PartStanding.Installed && part.Part.PartId == partId);

    /// <summary>The records changed: the marks and values of the success conditions shown follow, and so do the succeeded techs.</summary>
    private void RefreshRecords()
    {
        if (_explanations is null || _techs is null)
            return;
        if (TechId is { } shown && _techs.TryGet(shown, out var shownTech))
        {
            foreach (var trial in Trials)
                Mark(trial, shownTech);
        }
        foreach (var choice in Choices)
            choice.IsSucceeded = _techs.TryGet(choice.TechId, out var tech) && tech.HasSucceeded(RecordsOf(tech.Id));
        // What a judge saw is no longer said for a condition met.
        var met = _records.Values.Sum(kept => kept.Met.Count);
        if (met != _metConditions)
        {
            _metConditions = met;
            HintsChanged(textsToo: true);
        }
    }

    private TechRecords RecordsOf(string techId) => _records.GetValueOrDefault(techId) ?? TechRecords.None;

    /// <summary>
    /// A trial's mark, records and whether it is shown, read from what the career kept for the tech's conditions on its
    /// validation: the mark and records come with each condition met, the trial stays while one is still open.
    /// </summary>
    private void Mark(TrialProgressViewModel trial, TechData tech)
    {
        var kept = RecordsOf(tech.Id);
        trial.IsMet = tech.HasMetConditionOn(trial.ValidationId, kept);
        trial.IsOpen = tech.HasUnmetConditionOn(trial.ValidationId, kept);
        trial.Records = _techs!.TryGetValidation(trial.ValidationId, out var validation)
            ? RecordValues.Of(_explanations!.Context.Localizer, _techs, trial.ValidationId, validation, kept.Values)
            : [];
    }

    /// <summary>Makes the progress of the tech shown again, in the player's language.</summary>
    private void RefreshProgress()
    {
        if (_explanations is null || _techs is null || TechId is not { } techId || !_techs.TryGet(techId, out var tech))
        {
            Trials = [];
            PartsToPlace = [];
            BuyMissingPartsCommand.NotifyCanExecuteChanged();
            return;
        }

        var context = _explanations.Context;
        var trials = new List<TrialProgressViewModel>();
        foreach (var id in tech.Validations)
        {
            // A validation no mod gives never runs: there is no trial to show.
            if (_techs.TryGetValidation(id, out var validation))
            {
                var trial = new TrialProgressViewModel(
                    id, context.Localizer[validation.NameKey], Math.Max(1, validation.TrialLength), _trials.GetValueOrDefault(id));
                Mark(trial, tech);
                trials.Add(trial);
            }
        }
        Trials = trials;
        PartsToPlace =
        [
            .. tech.PartsToPlace.Select(part => new PartToPlaceViewModel(
                part.PartId, context.Parts.TryGet(part.PartId, out var known) ? context.Localizer[known.Data.NameKey] : part.PartId,
                part.Count, CountPlaced(part.PartId))),
        ];
        BuyMissingPartsCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// The player chooses the tech to explain, in the panel, in the Tech tree or by the announcement of its unlock: it is
    /// shown, no longer marked as new, and stays shown when other techs unlock. A tech still locked cannot be chosen:
    /// nothing changes.
    /// </summary>
    public void Choose(string techId)
    {
        ArgumentNullException.ThrowIfNull(techId);
        if (!_unlocked.Contains(techId))
            return;
        if (techId != TechId)
            _stateChanged = true;
        Show(techId);
        Mark(NewTechs.Remove(techId));
    }

    private bool CanShow(string techId) => _unlocked.Contains(techId) && _explanations?.Techs.Contains(techId) == true;

    /// <summary>The techs marked as new changed, if they did: the career has to keep them.</summary>
    private void Mark(ImmutableSortedSet<string> techs)
    {
        if (ReferenceEquals(techs, NewTechs))
            return;
        NewTechs = techs;
        _stateChanged = true;
    }

    partial void OnNewTechsChanged(ImmutableSortedSet<string> value)
    {
        foreach (var choice in Choices)
            choice.IsNew = value.Contains(choice.TechId);
    }

    private void Show(string techId)
    {
        if (_explanations is null || _explanation?.TechId == techId)
            return;

        Release();
        _explanation = new TechExplanation(_explanations, techId);
        _explanation.PropertyChanged += OnExplanationChanged;
        var pinsChanged = RefreshPinStates();
        OnPropertyChanged(nameof(TechId));
        if (pinsChanged)
            OnPropertyChanged(nameof(PinStates));
        OnPropertyChanged(nameof(Document));
        OnPropertyChanged(nameof(SectionCount));
        OnPropertyChanged(nameof(OpenSections));
        OnPropertyChanged(nameof(Shown));
        RefreshProgress();
        HintsChanged(textsToo: true);
    }

    /// <summary>The player asked, in the context menu of a part, to read its Datasheet; carries the part's id.</summary>
    public event EventHandler<string>? DatasheetRequested;

    /// <summary>The player asks to read the Datasheet of a part.</summary>
    public void RequestDatasheet(string partId)
    {
        ArgumentNullException.ThrowIfNull(partId);
        DatasheetRequested?.Invoke(this, partId);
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
        if (_explanations is not null)
            _explanations.Context.Localizer.LanguageChanged -= OnLanguageChanged;
        if (_hints is not null)
        {
            _hints.Context.Localizer.LanguageChanged -= OnHintTextsChanged;
            _hints.Context.Values.Changed -= OnHintValuesChanged;
        }
    }

    /// <summary>Whether the tech has a success condition on the validation not yet met.</summary>
    private bool StillToMeet(string techId, string validationId)
    {
        if (_techs is null || !_techs.TryGet(techId, out var tech))
            return true;
        return tech.HasUnmetConditionOn(validationId, RecordsOf(techId));
    }

    /// <summary>Whether the tech has anything to hint: validations a judge watches, or written pointers.</summary>
    private bool Offers(string techId) => _hints!.ValidationsOf(techId).Count > 0 || _hints.PointersOf(techId).Count > 0;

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
        {
            // A condition met for good: its judge no longer looks at the build, and the game no longer says what it saw.
            if (StillToMeet(tech, seen.ValidationId))
                blocks.Add(_hints.Seen(seen));
        }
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

    /// <summary>Makes the choices again, in the tree's order and the player's language.</summary>
    private void RefreshChoices()
    {
        if (_explanations is null)
            return;
        var localizer = _explanations.Context.Localizer;
        var choices = new List<InstructionChoice>();
        foreach (var tech in _explanations.Techs)
        {
            if (_unlocked.Contains(tech))
            {
                var data = _techs is not null && _techs.TryGet(tech, out var known) ? known : null;
                choices.Add(new InstructionChoice(tech, data is not null ? localizer[data.NameKey] : tech)
                {
                    IsNew = NewTechs.Contains(tech),
                    IsSucceeded = data is not null && data.HasSucceeded(RecordsOf(data.Id)),
                });
            }
        }
        Choices = choices;
        OnPropertyChanged(nameof(Shown));
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        RefreshChoices();
        RefreshProgress();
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

    private void OnExplanationChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (RefreshPinStates())
            OnPropertyChanged(nameof(PinStates));
        OnPropertyChanged(nameof(Document));
        OnPropertyChanged(nameof(SectionCount));
        OnPropertyChanged(nameof(OpenSections));
    }

    /// <summary>The hints of one tech: how many times the player asked, and what the judges last said they saw.</summary>
    private sealed class HintProgress
    {
        public int Asked { get; set; }

        public IReadOnlyList<WhatTheJudgeSaw>? Seen { get; set; }
    }
}

/// <summary>A tech the player may choose to explain in the Instruction panel.</summary>
public sealed partial class InstructionChoice(string techId, string name) : ObservableObject
{
    /// <summary>The tech's id: <c>core.hard-wired-nop</c>.</summary>
    public string TechId { get; } = techId;

    /// <summary>Its name in the player's language.</summary>
    public string Name { get; } = name;

    /// <summary>Whether it is marked as new: unlocked, and not opened yet.</summary>
    [ObservableProperty]
    public partial bool IsNew { get; internal set; }

    /// <summary>Whether it is marked as succeeded: all its validations have a record. A tech without one never is.</summary>
    [ObservableProperty]
    public partial bool IsSucceeded { get; internal set; }
}
