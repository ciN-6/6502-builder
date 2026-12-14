using System.Diagnostics.CodeAnalysis;
using RetroComputer.Game.Mods;

namespace RetroComputer.Game;

/// <summary>
/// The techs and their prerequisites, which follow from their unlock conditions: a part placed needs the
/// techs whose batch holds it, a record threshold the tech that carries its validation. Computed and
/// checked when it is built: an unknown part or validation, or a cycle, is an error naming the file.
/// Only read once built.
/// </summary>
public sealed class TechTree
{
    private readonly Dictionary<string, TechData> _byId = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<string>> _prerequisites = new(StringComparer.Ordinal);

    /// <summary>A tree with no tech.</summary>
    public static TechTree Empty { get; } = new([], new PartRegistry());

    /// <param name="techs">The techs, in load order; ids are unique.</param>
    /// <param name="parts">The parts their batches and conditions may name.</param>
    /// <exception cref="ModLoadException">A tech names an unknown part or validation, or the prerequisites make a cycle.</exception>
    public TechTree(IEnumerable<TechData> techs, PartRegistry parts)
    {
        ArgumentNullException.ThrowIfNull(techs);
        ArgumentNullException.ThrowIfNull(parts);

        Techs = [.. techs];
        foreach (var tech in Techs)
        {
            if (!_byId.TryAdd(tech.Id, tech))
                throw new ModLoadException(tech.Source, $"a second tech has the id '{tech.Id}'.");
        }

        foreach (var tech in Techs)
            _prerequisites[tech.Id] = Prerequisites(tech, parts);
        RequireNoCycle();
    }

    /// <summary>The techs, in load order.</summary>
    public IReadOnlyList<TechData> Techs { get; }

    /// <summary>The tech with this id.</summary>
    public bool TryGet(string id, [NotNullWhen(true)] out TechData? tech) => _byId.TryGetValue(id, out tech);

    /// <summary>The ids of the techs <paramref name="techId"/> needs before it, in id order.</summary>
    public IReadOnlyList<string> PrerequisitesOf(string techId) => _prerequisites[techId];

    private IReadOnlyList<string> Prerequisites(TechData tech, PartRegistry parts)
    {
        foreach (var part in tech.Batch)
        {
            if (!parts.TryGet(part.PartId, out _))
                throw new ModLoadException(tech.Source, $"the batch of '{tech.Id}' holds the unknown part '{part.PartId}'.");
        }

        var prerequisites = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var condition in tech.UnlockConditions)
        {
            switch (condition)
            {
                case PartPlaced placed:
                    if (!parts.TryGet(placed.PartId, out _))
                        throw new ModLoadException(tech.Source, $"'{tech.Id}' waits for the unknown part '{placed.PartId}' to be placed.");
                    foreach (var other in Techs)
                    {
                        if (other.Batch.Any(part => part.PartId == placed.PartId))
                            prerequisites.Add(other.Id);
                    }
                    break;

                case RecordThreshold threshold:
                    var carriers = Techs.Where(other => other.Validations.Contains(threshold.ValidationId)).ToList();
                    if (carriers.Count == 0)
                        throw new ModLoadException(tech.Source, $"'{tech.Id}' waits for a record of the unknown validation '{threshold.ValidationId}'.");
                    foreach (var carrier in carriers)
                        prerequisites.Add(carrier.Id);
                    break;
            }
        }
        return [.. prerequisites];
    }

    private void RequireNoCycle()
    {
        var done = new HashSet<string>(StringComparer.Ordinal);
        var path = new List<string>();
        foreach (var tech in Techs)
            Visit(tech.Id, done, path);
    }

    private void Visit(string id, HashSet<string> done, List<string> path)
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
            Visit(prerequisite, done, path);
        path.RemoveAt(path.Count - 1);
        done.Add(id);
    }
}
