using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The Tech tree panel: every tech of the career's mods in the tree's order, unlocked or not, with its unlock conditions
/// its success conditions and the records they kept with their values, as the career's summary has them, a succeeded tech
/// marked.
/// Choosing an unlocked tech shows its explanation in the Instruction panel. Its texts follow the language; they are made
/// again only when the summary's version or the language changes, never per frame.
/// </summary>
public sealed partial class TechTreeViewModel : ObservableObject, IDisposable
{
    /// <summary>The state of a tech unlocked.</summary>
    public const string UnlockedKey = "core.ui.tech-tree.unlocked";

    /// <summary>The state of a tech still locked.</summary>
    public const string LockedKey = "core.ui.tech-tree.locked";

    /// <summary>A tech with no unlock condition, unlocked when the career starts.</summary>
    public const string NoConditionKey = "core.ui.tech-tree.no-condition";

    /// <summary>A part placed on the main build: <c>{part}</c> (name key).</summary>
    public const string PartPlacedKey = "core.ui.tech-tree.part-placed";

    /// <summary>Another tech succeeded: <c>{tech}</c> (name key).</summary>
    public const string TechSucceededKey = "core.ui.tech-tree.tech-succeeded";

    /// <summary>A success condition: <c>{validation}</c> (name key), <c>{threshold}</c>, written as its metric's values are.</summary>
    public const string SuccessConditionKey = "core.ui.tech-tree.success-condition";

    /// <summary>A record and its value: <c>{validation}</c> (name key), <c>{value}</c>, written as its metric's values are.</summary>
    public const string RecordKey = "core.ui.tech-tree.record";

    /// <summary>A metric with no record yet: <c>{validation}</c> (name key), <c>{metric}</c>, raw.</summary>
    public const string NoRecordKey = "core.ui.tech-tree.no-record";

    /// <summary>Every key of the panel's texts.</summary>
    public static IReadOnlyList<string> Keys { get; } = [UnlockedKey, LockedKey, NoConditionKey, PartPlacedKey, TechSucceededKey, SuccessConditionKey, RecordKey, NoRecordKey];

    private readonly Localizer _localizer;
    private readonly TechTree _techs;
    private readonly PartRegistry _parts;
    private CareerSummary? _summary;

    /// <param name="localizer">Translates the texts.</param>
    /// <param name="techs">The tech tree.</param>
    /// <param name="parts">The parts, whose names the "part placed" conditions show.</param>
    /// <param name="choose">Shows the explanation of a tech the player chose; nothing unless given.</param>
    public TechTreeViewModel(Localizer localizer, TechTree techs, PartRegistry parts, Action<string>? choose = null)
    {
        ArgumentNullException.ThrowIfNull(localizer);
        ArgumentNullException.ThrowIfNull(techs);
        ArgumentNullException.ThrowIfNull(parts);
        _localizer = localizer;
        _techs = techs;
        _parts = parts;
        Techs = [.. techs.Techs.Select(tech => new TechNodeViewModel(tech.Id, choose ?? (_ => { })))];
        _localizer.LanguageChanged += OnLanguageChanged;
        Refresh();
    }

    /// <summary>One line per tech, in the tree's order: each after its prerequisites.</summary>
    public IReadOnlyList<TechNodeViewModel> Techs { get; }

    /// <summary>Follows the career's summary; does nothing while its version is the one already shown.</summary>
    public void Update(CareerSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        if (summary.Version == _summary?.Version)
            return;
        _summary = summary;
        Refresh();
    }

    /// <summary>The tech the Instruction panel shows, marked in the tree; none marks none.</summary>
    public void OnShown(string? techId)
    {
        foreach (var node in Techs)
            node.IsShown = node.TechId == techId;
    }

    /// <summary>The techs unlocked that the player has not opened yet, marked as new in the tree.</summary>
    public void OnNew(IReadOnlySet<string> techIds)
    {
        ArgumentNullException.ThrowIfNull(techIds);
        foreach (var node in Techs)
            node.IsNew = techIds.Contains(node.TechId);
    }

    public void Dispose() => _localizer.LanguageChanged -= OnLanguageChanged;

    private void OnLanguageChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        var unlocked = _summary?.UnlockedTechs ?? ImmutableSortedSet<string>.Empty;
        var summary = _summary;
        foreach (var node in Techs)
        {
            var tech = _techs.TryGet(node.TechId, out var data) ? data : throw new InvalidOperationException($"No tech {node.TechId}.");
            node.Name = _localizer[tech.NameKey];
            node.IsUnlocked = unlocked.Contains(tech.Id);
            node.State = _localizer[node.IsUnlocked ? UnlockedKey : LockedKey];
            node.Conditions = tech.UnlockConditions.Count == 0 ? [_localizer[NoConditionKey]] : [.. tech.UnlockConditions.Select(Condition)];
            var kept = summary?.RecordsOf(tech.Id) ?? TechRecords.None;
            node.SuccessConditions = [.. tech.SuccessConditions.Select(SuccessCondition)];
            node.Records = [.. RecordsOf(tech, kept.Values)];
            node.IsSucceeded = tech.HasSucceeded(kept);
        }
    }

    private string Condition(UnlockCondition condition) => condition switch
    {
        PartPlaced placed => _localizer.Format(new Message(PartPlacedKey,
            _parts.TryGet(placed.PartId, out var part) ? MessageArgument.Key("part", part.Data.NameKey) : MessageArgument.Raw("part", placed.PartId))),
        SucceededTech succeeded => _localizer.Format(new Message(TechSucceededKey,
            MessageArgument.Key("tech", (_techs.TryGet(succeeded.TechId, out var awaited) ? awaited : throw new InvalidOperationException($"No tech {succeeded.TechId}.")).NameKey))),
        _ => condition.ToString() ?? "",
    };

    private string SuccessCondition(SuccessCondition condition) => _localizer.Format(new Message(SuccessConditionKey,
        ValidationName(condition.ValidationId),
        MessageArgument.Raw("threshold", RecordValues.Value(_localizer, _techs, condition.ValidationId, condition.Metric, condition.Threshold))));

    private IEnumerable<string> RecordsOf(TechData tech, ImmutableSortedDictionary<RecordId, double> records)
    {
        foreach (var validationId in tech.Validations)
        {
            if (!_techs.TryGetValidation(validationId, out var validation))
                continue;
            foreach (var metric in validation.Metrics)
            {
                yield return records.TryGetValue(new RecordId(validationId, metric.Id), out var value)
                    ? _localizer.Format(new Message(RecordKey, ValidationName(validationId), MessageArgument.Raw("value", RecordValues.Value(_localizer, _techs, validationId, metric.Id, value))))
                    : _localizer.Format(new Message(NoRecordKey, ValidationName(validationId), MessageArgument.Raw("metric", metric.Id)));
            }
        }
    }

    private MessageArgument ValidationName(string validationId) =>
        _techs.TryGetValidation(validationId, out var validation)
            ? MessageArgument.Key("validation", validation.NameKey)
            : MessageArgument.Raw("validation", validationId);

}

/// <summary>A tech in the Tech tree: its name, whether it is unlocked or succeeded, its unlock conditions and its records.</summary>
public sealed partial class TechNodeViewModel(string techId, Action<string> choose) : ObservableObject
{
    /// <summary>The tech's id: <c>core.hard-wired-nop</c>.</summary>
    public string TechId { get; } = techId;

    /// <summary>Its translated name.</summary>
    [ObservableProperty]
    public partial string Name { get; internal set; } = "";

    /// <summary>"Unlocked" or "Locked", translated.</summary>
    [ObservableProperty]
    public partial string State { get; internal set; } = "";

    /// <summary>Whether the career unlocked it; only an unlocked tech can be chosen.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ChooseCommand))]
    public partial bool IsUnlocked { get; internal set; }

    /// <summary>Whether the Instruction panel shows its explanation.</summary>
    [ObservableProperty]
    public partial bool IsShown { get; internal set; }

    /// <summary>Whether it is marked as new: unlocked, and not opened yet.</summary>
    [ObservableProperty]
    public partial bool IsNew { get; internal set; }

    /// <summary>Whether it is marked as succeeded: all its success conditions are met. A tech without one never is.</summary>
    [ObservableProperty]
    public partial bool IsSucceeded { get; internal set; }

    /// <summary>Its unlock conditions, all required, translated.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Conditions { get; internal set; } = [];

    /// <summary>Its success conditions, translated: what each of its validations has to reach.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> SuccessConditions { get; internal set; } = [];

    /// <summary>The records its success conditions kept, one per metric of its validations, with their values or none yet, translated.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Records { get; internal set; } = [];

    /// <summary>Shows its explanation in the Instruction panel.</summary>
    [RelayCommand(CanExecute = nameof(IsUnlocked))]
    private void Choose() => choose(TechId);
}
