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
    private readonly SortedDictionary<string, string> _equipmentGrades = new(StringComparer.Ordinal);

    private readonly SortedDictionary<RecordId, double> _records = new(RecordId.Comparer);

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
    /// The grade of each piece of equipment it owns, by part id: equipment, such as an instrument or the clock
    /// module, is bought once at a grade and kept, and placed at that grade.
    /// </summary>
    public IReadOnlyDictionary<string, string> EquipmentGrades => _equipmentGrades;

    /// <summary>
    /// Its records: the best value each metric of each validation reached over a complete trial on the main build.
    /// A metric with no complete trial yet has none.
    /// </summary>
    public IReadOnlyDictionary<RecordId, double> Records => _records;

    /// <summary>Where the panels of its drawers sit; <see langword="null"/> for the default arrangement.</summary>
    public DrawerLayout? DrawerLayout { get; set; }

    /// <summary>What its Instruction panel shows; <see langword="null"/> until the view says.</summary>
    public InstructionPanelState? InstructionPanel { get; set; }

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
    /// batch goes into the inventory and its money is paid, which clears any debt first.
    /// </summary>
    /// <param name="techs">The tech tree.</param>
    /// <returns>The techs unlocked, in the tree's order.</returns>
    public IReadOnlyList<TechData> UnlockReadyTechs(TechTree techs)
    {
        ArgumentNullException.ThrowIfNull(techs);

        var unlocked = new List<TechData>();
        foreach (var tech in techs.Techs)
        {
            if (_unlockedTechs.Contains(tech.Id) || !AreMet(tech)) continue;

            _unlockedTechs.Add(tech.Id);
            _partsPlaced.Remove(tech.Id);
            foreach (var part in tech.Batch)
                Inventory.Add(part.PartId, part.Count);
            Money = new Money(Money.Cents + tech.Money.Cents);
            unlocked.Add(tech);
        }
        return unlocked;
    }

    /// <summary>
    /// The career owns a piece of equipment at a grade, from now on: bought, or handed out by a tech at its first
    /// grade. A better grade bought later replaces it.
    /// </summary>
    /// <param name="partId">The equipment's part id: <c>core.clock-module</c>.</param>
    /// <param name="grade">The grade's id.</param>
    public void OwnGrade(string partId, string grade)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(partId);
        ArgumentException.ThrowIfNullOrWhiteSpace(grade);
        _equipmentGrades[partId] = grade;
    }

    /// <summary>
    /// A complete trial on the main build measured a metric: its record rises if the value beats it, or is set if there
    /// was none. Record thresholds are not checked here: <see cref="UnlockReadyTechs"/> does.
    /// </summary>
    /// <param name="record">The validation and the metric.</param>
    /// <param name="value">What the metric measured over the trial.</param>
    /// <returns>Whether the record changed.</returns>
    public bool Measured(RecordId record, double value)
    {
        if (!double.IsFinite(value)) return false;
        if (_records.TryGetValue(record, out var best) && best >= value) return false;
        _records[record] = value;
        return true;
    }

    /// <summary>Whether the tech is unlocked.</summary>
    public bool IsUnlocked(string techId) => _unlockedTechs.Contains(techId);

    /// <summary>Whether the metric of the validation has a record.</summary>
    public bool HasRecord(RecordId record) => _records.ContainsKey(record);

    /// <summary>
    /// Whether the tech has succeeded: it has validations and each has a record. Read from the records, never stored; a
    /// tech without a validation never succeeds.
    /// </summary>
    public bool HasSucceeded(TechData tech)
    {
        ArgumentNullException.ThrowIfNull(tech);
        return _records.HasSucceeded(tech);
    }

    /// <summary>A record reached earlier, as a saved career brings it back.</summary>
    internal void RestoreRecord(RecordId record, double value) => _records[record] = value;

    /// <summary>A tech unlocked earlier, as a saved career brings it back: nothing is handed out again.</summary>
    internal void RestoreUnlocked(string techId) => _unlockedTechs.Add(techId);

    /// <summary>A "part placed" unlock condition met earlier, as a saved career brings it back.</summary>
    internal void RestorePartPlaced(string techId, string partId)
    {
        if (!_partsPlaced.TryGetValue(techId, out var parts))
            _partsPlaced[techId] = parts = new SortedSet<string>(StringComparer.Ordinal);
        parts.Add(partId);
    }

    private bool AreMet(TechData tech)
    {
        foreach (var condition in tech.UnlockConditions)
        {
            var met = condition switch
            {
                PartPlaced placed => _partsPlaced.TryGetValue(tech.Id, out var parts) && parts.Contains(placed.PartId),
                RecordThreshold threshold => _records.TryGetValue(new RecordId(threshold.ValidationId, threshold.Metric), out var record)
                    && record > threshold.Threshold,
                _ => false,
            };
            if (!met) return false;
        }
        return true;
    }
}
