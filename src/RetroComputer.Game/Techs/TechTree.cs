using System.Diagnostics.CodeAnalysis;
using RetroComputer.Game.Mods;
using RetroComputer.Modding;

namespace RetroComputer.Game;

/// <summary>
/// The techs and their prerequisites, which follow from their unlock conditions: a part placed needs the
/// techs whose batch holds it, a succeeded tech that tech. Computed and
/// checked when it is built: an unknown part or validation, or a cycle, is an error naming the file.
/// It also holds the validations the mods give, which the techs' success conditions name by id. Only read once built.
/// </summary>
public sealed class TechTree
{
    private readonly Dictionary<string, TechData> _byId = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<string>> _prerequisites = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IValidation> _validations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _batchGrades = new(StringComparer.Ordinal);

    /// <summary>A tree with no tech.</summary>
    public static TechTree Empty { get; } = new([], new PartRegistry());

    /// <param name="techs">The techs, in load order; ids are unique.</param>
    /// <param name="parts">The parts their batches and conditions may name.</param>
    /// <param name="validations">
    /// The validations the mods give, ids unique; none unless given. A success condition may name a validation no mod gives,
    /// which never runs; one naming a validation given must name one of its metrics.
    /// </param>
    /// <exception cref="ModLoadException">A tech names an unknown part, tech or metric, or the prerequisites make a cycle.</exception>
    public TechTree(IEnumerable<TechData> techs, PartRegistry parts, IEnumerable<IValidation>? validations = null)
    {
        ArgumentNullException.ThrowIfNull(techs);
        ArgumentNullException.ThrowIfNull(parts);

        List<IValidation> given = [.. validations ?? []];
        foreach (var validation in given)
        {
            if (!_validations.TryAdd(validation.Id, validation))
                throw new ArgumentException($"Two validations have the id '{validation.Id}'.", nameof(validations));
        }
        Validations = given;

        List<TechData> loaded = [.. techs];
        foreach (var tech in loaded)
        {
            if (!_byId.TryAdd(tech.Id, tech))
                throw new ModLoadException(tech.Source, $"a second tech has the id '{tech.Id}'.");
        }

        foreach (var tech in loaded)
            _prerequisites[tech.Id] = Prerequisites(tech, loaded, parts, _validations);
        Techs = InTreeOrder(loaded);

        foreach (var tech in loaded)
        {
            foreach (var batch in tech.Batch)
            {
                if (parts.TryGet(batch.PartId, out var part))
                    _batchGrades[batch.PartId] = part.Data.LowestGrade.Id;
            }
        }
    }

    /// <summary>The techs in tree order: each after its prerequisites, otherwise in load order.</summary>
    public IReadOnlyList<TechData> Techs { get; }

    /// <summary>The validations the mods give, in load order.</summary>
    public IReadOnlyList<IValidation> Validations { get; }

    /// <summary>The validation with this id.</summary>
    public bool TryGetValidation(string id, [NotNullWhen(true)] out IValidation? validation) => _validations.TryGetValue(id, out validation);

    /// <summary>The tech with this id.</summary>
    public bool TryGet(string id, [NotNullWhen(true)] out TechData? tech) => _byId.TryGetValue(id, out tech);

    /// <summary>
    /// The grade a tech's batch hands out copies of a part at: the part's lowest (<see cref="PartData.LowestGrade"/>).
    /// </summary>
    /// <param name="partId">A part some tech's batch holds.</param>
    public string? BatchGradeOf(string partId) => _batchGrades.GetValueOrDefault(partId);

    /// <summary>
    /// The ids of the completed techs: those a tech that follows them in the tree has unlocked, the unlocked tech's
    /// prerequisites, all the way back. A completed tech is not necessarily unlocked itself.
    /// </summary>
    /// <param name="unlockedTechs">The ids of the techs the career unlocked.</param>
    public HashSet<string> CompletedTechs(IReadOnlyCollection<string> unlockedTechs)
    {
        ArgumentNullException.ThrowIfNull(unlockedTechs);

        var completed = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>(Techs.Where(tech => unlockedTechs.Contains(tech.Id)).Select(tech => tech.Id));
        while (pending.TryPop(out var id))
        {
            foreach (var prerequisite in PrerequisitesOf(id))
            {
                if (completed.Add(prerequisite))
                    pending.Push(prerequisite);
            }
        }
        return completed;
    }

    /// <summary>The ids of the techs <paramref name="techId"/> needs before it, in id order.</summary>
    public IReadOnlyList<string> PrerequisitesOf(string techId) => _prerequisites[techId];

    private static IReadOnlyList<string> Prerequisites(
        TechData tech, List<TechData> techs, PartRegistry parts, Dictionary<string, IValidation> validations)
    {
        foreach (var part in tech.Batch)
        {
            if (!parts.TryGet(part.PartId, out _))
                throw new ModLoadException(tech.Source, $"the batch of '{tech.Id}' holds the unknown part '{part.PartId}'.");
        }
        foreach (var unlocked in tech.UnlockedParts)
        {
            if (!parts.TryGet(unlocked.PartId, out var part))
                throw new ModLoadException(tech.Source, $"'{tech.Id}' unlocks the unknown part '{unlocked.PartId}'.");
            if (unlocked.Grade is not null && !part.HasGrade(unlocked.Grade))
                throw new ModLoadException(tech.Source, $"'{tech.Id}' unlocks the unknown grade '{unlocked.Grade}' of '{unlocked.PartId}'.");
        }
        foreach (var toPlace in tech.PartsToPlace)
        {
            if (!parts.TryGet(toPlace.PartId, out var part))
                throw new ModLoadException(tech.Source, $"'{tech.Id}' has the unknown part '{toPlace.PartId}' placed.");
            if (part.Data.Package is WirePackage)
                throw new ModLoadException(tech.Source, $"'{tech.Id}' lists the wire '{toPlace.PartId}' in its parts to place, which leave wires out.");
        }

        var prerequisites = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var condition in tech.UnlockConditions)
        {
            switch (condition)
            {
                case PartPlaced placed:
                    if (!parts.TryGet(placed.PartId, out _))
                        throw new ModLoadException(tech.Source, $"'{tech.Id}' waits for the unknown part '{placed.PartId}' to be placed.");
                    foreach (var other in techs)
                    {
                        if (other.Batch.Any(part => part.PartId == placed.PartId))
                            prerequisites.Add(other.Id);
                    }
                    break;

                case SucceededTech succeeded:
                    var awaited = techs.FirstOrDefault(other => other.Id == succeeded.TechId)
                        ?? throw new ModLoadException(tech.Source, $"'{tech.Id}' waits for the unknown tech '{succeeded.TechId}' to succeed.");
                    if (awaited.SuccessConditions.Count == 0)
                        throw new ModLoadException(tech.Source, $"'{tech.Id}' waits for '{awaited.Id}' to succeed, which has no success condition and never does.");
                    prerequisites.Add(succeeded.TechId);
                    break;
            }
        }
        foreach (var condition in tech.SuccessConditions)
        {
            if (validations.TryGetValue(condition.ValidationId, out var validation)
                && !validation.Metrics.Any(metric => metric.Id == condition.Metric))
                throw new ModLoadException(tech.Source, $"'{tech.Id}' succeeds on the metric '{condition.Metric}', which the validation '{condition.ValidationId}' does not take.");
        }
        return [.. prerequisites];
    }

    /// <summary>The techs, each after its prerequisites; a cycle is an error.</summary>
    private List<TechData> InTreeOrder(List<TechData> loaded)
    {
        var done = new HashSet<string>(StringComparer.Ordinal);
        var path = new List<string>();
        var order = new List<TechData>(loaded.Count);
        foreach (var tech in loaded)
            Visit(tech.Id, done, path, order);
        return order;
    }

    private void Visit(string id, HashSet<string> done, List<string> path, List<TechData> order)
    {
        if (done.Contains(id)) return;

        var start = path.IndexOf(id);
        if (start >= 0)
        {
            var cycle = string.Join(" → ", path.Skip(start).Append(id));
            throw new ModLoadException(_byId[id].Source, $"the prerequisites of the techs make a cycle: {cycle}.");
        }

        path.Add(id);
        foreach (var prerequisite in _prerequisites[id])
            Visit(prerequisite, done, path, order);
        path.RemoveAt(path.Count - 1);
        done.Add(id);
        order.Add(_byId[id]);
    }
}
