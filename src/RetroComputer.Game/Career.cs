using System.Collections.Immutable;
using RetroComputer.Game.Drawers;
using RetroComputer.Modding;

namespace RetroComputer.Game;

/// <summary>
/// One game the player has going. For now: the main build on its workbench, the inventory, the money,
/// the records, the unlocked techs and the unlock conditions already met, the Editor's image and assembly source, where the panels of its drawers sit and what its Instruction panel shows. Once
/// handed to the logic thread, only that thread touches it.
/// </summary>
public sealed class Career
{
    private readonly SortedSet<string> _unlockedTechs = new(StringComparer.Ordinal);

    /// <summary>For each tech, the success conditions met and the records of the trials that met them.</summary>
    private readonly Dictionary<string, TechState> _records = new(StringComparer.Ordinal);

    /// <summary>For each locked tech, the parts of its "part placed" unlock conditions placed so far.</summary>
    private readonly SortedDictionary<string, SortedSet<string>> _partsPlaced = new(StringComparer.Ordinal);

    /// <param name="money">The money it starts with.</param>
    public Career(Money money = default)
    {
        Money = money;
    }

    /// <summary>The workbench of the main build.</summary>
    public Workbench MainWorkbench { get; } = new();

    /// <summary>The image of the Editor, which the player writes in hex; erased in a new career.</summary>
    public EditorImage Editor { get; } = new();

    /// <summary>
    /// The Editor's assembly source, which the player writes once <em>Assembly</em> is unlocked and assembles into
    /// <see cref="Editor"/>; empty in a new career.
    /// </summary>
    public string EditorSource { get; private set; } = "";

    /// <summary>
    /// Whether the Editor's source and image no longer match: one of them changed since the source was last assembled
    /// into the image. A new career's empty source and erased image match.
    /// </summary>
    public bool IsEditorOutOfDate { get; set; }

    /// <summary>Gives the Editor a new source; a source that changes no longer matches the image.</summary>
    /// <returns>Whether it changed.</returns>
    public bool SetEditorSource(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source == EditorSource)
            return false;
        EditorSource = source;
        IsEditorOutOfDate = true;
        return true;
    }

    /// <summary>The Editor's source and whether it matches the image, as a saved career or a chip read back brings them.</summary>
    internal void RestoreEditorSource(string source, bool isOutOfDate)
    {
        ArgumentNullException.ThrowIfNull(source);
        EditorSource = source;
        IsEditorOutOfDate = isOutOfDate;
    }

    /// <summary>The parts owned but not placed.</summary>
    public Inventory Inventory { get; } = new();

    /// <summary>The money, exact to the cent; it may go negative.</summary>
    public Money Money { get; set; }

    /// <summary>The ids of the techs unlocked, which never lock again. Empty until techs exist.</summary>
    public IReadOnlyCollection<string> UnlockedTechs => _unlockedTechs;

    /// <summary>
    /// For each locked tech, the parts of its "part placed" unlock conditions already placed on the main
    /// build, which stay met.
    /// </summary>
    public IEnumerable<KeyValuePair<string, IReadOnlyCollection<string>>> PartsPlaced
    {
        get
        {
            foreach (var (tech, parts) in _partsPlaced)
                yield return new(tech, parts);
        }
    }

    /// <summary>
    /// The records of a tech: the value each metric took over the complete trial that met one of its success conditions,
    /// kept once and never changed. A metric with none has none.
    /// </summary>
    public IReadOnlyDictionary<RecordId, double> RecordsOf(string techId) => StateOf(techId).Values;

    /// <summary>The techs that have a success condition met, with what the career kept of them, as a summary shows it.</summary>
    internal ImmutableSortedDictionary<string, TechRecords> RecordsByTech()
    {
        var records = ImmutableSortedDictionary.CreateBuilder<string, TechRecords>(StringComparer.Ordinal);
        foreach (var (techId, state) in _records)
        {
            if (state.Met.Count > 0 || state.Values.Count > 0)
                records.Add(techId, state.ToRecords());
        }
        return records.ToImmutable();
    }

    /// <summary>Where the panels of its drawers sit; <see langword="null"/> for the default arrangement.</summary>
    public DrawerLayout? DrawerLayout { get; set; }

    /// <summary>What its Instruction panel shows; <see langword="null"/> until the view says.</summary>
    public InstructionPanelState? InstructionPanel { get; set; }

    /// <summary>What its Datasheet shows; <see langword="null"/> until the view says.</summary>
    public DatasheetPanelState? DatasheetPanel { get; set; }

    /// <summary>What its Opcode sheet shows; <see langword="null"/> until the view says.</summary>
    public OpcodeSheetPanelState? OpcodeSheetPanel { get; set; }

    /// <summary>
    /// A part was placed on <paramref name="workbench"/>. On the main build, it fills for good the "part
    /// placed" unlock condition of each locked tech waiting for that part, whatever its grade; the part
    /// may be removed afterwards. Anywhere else it counts for nothing.
    /// </summary>
    /// <param name="workbench">Where it was placed.</param>
    /// <param name="partId">The part's id: <c>core.w65c02s</c>.</param>
    /// <param name="techs">The tech tree.</param>
    public void PartPlaced(Workbench workbench, string partId, TechTree techs)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        ArgumentNullException.ThrowIfNull(techs);
        if (workbench != MainWorkbench) return;

        foreach (var tech in techs.Techs)
        {
            if (_unlockedTechs.Contains(tech.Id)) continue;
            foreach (var condition in tech.UnlockConditions)
            {
                if (condition is not PartPlaced placed || placed.PartId != partId) continue;
                if (!_partsPlaced.TryGetValue(tech.Id, out var parts))
                    _partsPlaced[tech.Id] = parts = new SortedSet<string>(StringComparer.Ordinal);
                parts.Add(partId);
            }
        }
    }

    /// <summary>
    /// Unlocks every locked tech whose unlock conditions are all met, a tech with none included: its
    /// batch goes into the inventory, each part at its first grade, and its money is paid, which clears any debt first.
    /// </summary>
    /// <param name="techs">The tech tree.</param>
    /// <returns>The techs unlocked, in the tree's order.</returns>
    public IReadOnlyList<TechData> UnlockReadyTechs(TechTree techs)
    {
        ArgumentNullException.ThrowIfNull(techs);

        var unlocked = new List<TechData>();
        foreach (var tech in techs.Techs)
        {
            if (_unlockedTechs.Contains(tech.Id) || !AreMet(tech, techs)) continue;

            _unlockedTechs.Add(tech.Id);
            _partsPlaced.Remove(tech.Id);
            foreach (var part in tech.Batch)
                Inventory.Add(part.PartId, techs.BatchGradeOf(part.PartId), part.Count);
            Money = new Money(Money.Cents + tech.Money.Cents);
            unlocked.Add(tech);
        }
        return unlocked;
    }

    /// <summary>
    /// Makes room, in the career, for the success conditions of a tech to be met later: <see cref="MeetCondition"/> then
    /// allocates nothing. Done when the judges are refreshed, never while a trial completes.
    /// </summary>
    /// <param name="techId">The tech's id.</param>
    /// <param name="conditions">How many of its success conditions may be met.</param>
    /// <param name="records">How many records those may keep, at most.</param>
    internal void MakeRoomToMeet(string techId, int conditions, int records)
    {
        var state = EnsureStateOf(techId);
        state.Met.EnsureCapacity(state.Met.Count + conditions);
        state.Values.EnsureCapacity(state.Values.Count + records);
    }

    /// <summary>
    /// A complete trial on the main build reached a success condition of an unlocked tech: it is met for good, and the
    /// trial's metrics become the tech's records, each kept as first written. Does nothing for a condition already met.
    /// Whether this unlocks techs is for <see cref="UnlockReadyTechs"/>. Allocates nothing once
    /// <see cref="MakeRoomToMeet"/> made room for it, which the logic loop does when the judges are refreshed.
    /// </summary>
    /// <param name="tech">The tech whose condition it is.</param>
    /// <param name="condition">The condition, one of the tech's.</param>
    /// <param name="trial">What each metric of the condition's validation measured over the trial.</param>
    /// <returns>Whether the condition was met just now.</returns>
    public bool MeetCondition(TechData tech, SuccessCondition condition, ReadOnlySpan<KeyValuePair<string, double>> trial)
    {
        ArgumentNullException.ThrowIfNull(tech);
        ArgumentNullException.ThrowIfNull(condition);
        if (!HasCondition(tech, condition) || IsConditionMet(tech.Id, condition))
            return false;

        var state = EnsureStateOf(tech.Id);
        state.Met.Add(condition.Id);
        foreach (var (metric, value) in trial)
        {
            if (double.IsFinite(value))
                state.Values.TryAdd(new RecordId(condition.ValidationId, metric), value);
        }
        return true;
    }

    private static bool HasCondition(TechData tech, SuccessCondition condition)
    {
        for (var i = 0; i < tech.SuccessConditions.Count; i++)
        {
            if (tech.SuccessConditions[i] == condition)
                return true;
        }
        return false;
    }

    /// <summary>Whether the tech's success condition is met.</summary>
    public bool IsConditionMet(string techId, SuccessCondition condition) => StateOf(techId).IsMet(condition.Id);

    /// <summary>Whether the tech has succeeded: it has success conditions, and all are met. Read from them, never stored.</summary>
    public bool HasSucceeded(TechData tech)
    {
        ArgumentNullException.ThrowIfNull(tech);
        return tech.HasSucceeded(StateOf(tech.Id));
    }

    /// <summary>Whether the tech has a success condition on the validation that is not met.</summary>
    public bool HasUnmetConditionOn(TechData tech, string validationId)
    {
        ArgumentNullException.ThrowIfNull(tech);
        return tech.HasUnmetConditionOn(validationId, StateOf(tech.Id));
    }

    /// <summary>Whether the tech is unlocked.</summary>
    public bool IsUnlocked(string techId) => _unlockedTechs.Contains(techId);

    /// <summary>A record kept earlier, as a saved career brings it back.</summary>
    internal void RestoreRecord(string techId, RecordId record, double value) => EnsureStateOf(techId).Values[record] = value;

    /// <summary>A success condition met earlier, as a saved career brings it back.</summary>
    internal void RestoreConditionMet(string techId, SuccessConditionId condition) => EnsureStateOf(techId).Met.Add(condition);

    /// <summary>What the career kept of a tech; nothing met and no record for a tech with none yet.</summary>
    private TechState StateOf(string techId) => _records.TryGetValue(techId, out var state) ? state : NoState;

    private TechState EnsureStateOf(string techId)
    {
        if (!_records.TryGetValue(techId, out var state))
            _records[techId] = state = new TechState();
        return state;
    }

    private static readonly TechState NoState = new();

    /// <summary>
    /// The conditions met and the records of one tech. Hash-based, so that room made at refresh is enough for what is
    /// kept while a trial completes.
    /// </summary>
    private sealed class TechState : IMetConditions
    {
        public Dictionary<RecordId, double> Values { get; } = [];

        public HashSet<SuccessConditionId> Met { get; } = [];

        public bool IsMet(SuccessConditionId condition) => Met.Contains(condition);

        public TechRecords ToRecords() => new(
            ImmutableSortedDictionary.CreateRange(RecordId.Comparer, Values),
            ImmutableSortedSet.CreateRange(SuccessConditionId.Comparer, Met));
    }

    /// <summary>A tech unlocked earlier, as a saved career brings it back: nothing is handed out again.</summary>
    internal void RestoreUnlocked(string techId) => _unlockedTechs.Add(techId);

    /// <summary>A "part placed" unlock condition met earlier, as a saved career brings it back.</summary>
    internal void RestorePartPlaced(string techId, string partId)
    {
        if (!_partsPlaced.TryGetValue(techId, out var parts))
            _partsPlaced[techId] = parts = new SortedSet<string>(StringComparer.Ordinal);
        parts.Add(partId);
    }

    private bool AreMet(TechData tech, TechTree techs)
    {
        foreach (var condition in tech.UnlockConditions)
        {
            var met = condition switch
            {
                PartPlaced placed => _partsPlaced.TryGetValue(tech.Id, out var parts) && parts.Contains(placed.PartId),
                SucceededTech succeeded => techs.TryGet(succeeded.TechId, out var awaited) && HasSucceeded(awaited),
                _ => false,
            };
            if (!met) return false;
        }
        return true;
    }
}
