using System.Diagnostics.CodeAnalysis;
using RetroComputer.Game.Mods;
using RetroComputer.Game.Validations;
using RetroComputer.Modding;

namespace RetroComputer.Game;

/// <summary>
/// The techs and their prerequisites, which follow from their unlock conditions: a succeeded tech needs
/// that tech. Computed and checked when it is built: an unknown part or validation, or a cycle, is an error naming the file.
/// It also holds the validations the mods give, which the techs' success conditions name by id. Only read once built.
/// </summary>
public sealed class TechTree
{
    private readonly Dictionary<string, TechData> _byId = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<string>> _prerequisites = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IValidation> _validations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ValidationInstance> _instances = new(StringComparer.Ordinal);

    /// <summary>A tree with no tech.</summary>
    public static TechTree Empty { get; } = new([], new PartRegistry());

    /// <param name="techs">The techs, in load order; ids are unique.</param>
    /// <param name="parts">The parts their unlocked parts and conditions may name.</param>
    /// <param name="validations">
    /// The validations the mods give, ids unique; none unless given. A success condition may name a validation no mod gives,
    /// which never runs; one naming a validation given must name one of its metrics, and give a value to each of its
    /// parameters and to no other, which it accepts.
    /// </param>
    /// <exception cref="ModLoadException">
    /// A tech names an unknown part, tech or metric, gives a validation an unknown, missing or refused parameter, or the
    /// prerequisites make a cycle.
    /// </exception>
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

        List<TechData> loaded = [.. techs];
        foreach (var tech in loaded)
        {
            if (!_byId.TryAdd(tech.Id, tech))
                throw new ModLoadException(tech.Source, $"a second tech has the id '{tech.Id}'.");
        }

        // A validation with no parameter is always an instance; one with parameters is one for each set of values a
        // success condition gives it, found in load order.
        var instances = new List<ValidationInstance>();
        var slots = new Dictionary<string, List<ValidationInstance>>(StringComparer.Ordinal);
        foreach (var validation in given)
        {
            var slot = slots[validation.Id] = [];
            if (validation.Parameters.Count > 0) continue;
            var instance = new ValidationInstance(validation.Id, validation);
            slot.Add(instance);
            _instances.Add(instance.Key, instance);
        }
        foreach (var tech in loaded)
        {
            foreach (var condition in tech.SuccessConditions)
            {
                if (!_validations.TryGetValue(condition.ValidationId, out var validation) || _instances.ContainsKey(condition.ValidationKey))
                    continue;
                IValidation configured;
                try
                {
                    configured = ValidationParameters.Configure(validation, condition.Values);
                }
                catch (ArgumentException exception)
                {
                    throw new ModLoadException(tech.Source, $"a success condition of '{tech.Id}': {exception.Message}", exception);
                }
                var instance = new ValidationInstance(condition.ValidationKey, configured);
                slots[validation.Id].Add(instance);
                _instances.Add(instance.Key, instance);
            }
        }
        foreach (var validation in given)
            instances.AddRange(slots[validation.Id]);
        Validations = instances;

        foreach (var tech in loaded)
            _prerequisites[tech.Id] = Prerequisites(tech, loaded, parts, _instances);
        Techs = InTreeOrder(loaded);
    }

    /// <summary>The techs in tree order: each after its prerequisites, otherwise in load order.</summary>
    public IReadOnlyList<TechData> Techs { get; }

    /// <summary>
    /// The validations the mods give, in load order, as the techs use them: one for each validation with no parameter,
    /// and, for one with parameters, one for each set of values a tech's success condition gives it, in the order the
    /// techs load.
    /// </summary>
    public IReadOnlyList<ValidationInstance> Validations { get; }

    /// <summary>The validation with this key (<see cref="SuccessCondition.ValidationKey"/>), configured for its values.</summary>
    public bool TryGetValidation(string key, [NotNullWhen(true)] out IValidation? validation)
    {
        if (_instances.TryGetValue(key, out var instance))
        {
            validation = instance.Validation;
            return true;
        }
        validation = null;
        return false;
    }

    /// <summary>The tech with this id.</summary>
    public bool TryGet(string id, [NotNullWhen(true)] out TechData? tech) => _byId.TryGetValue(id, out tech);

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

    private static void CheckExpectedConnections(TechData tech, ExpectedConnections expected, PartRegistry parts)
    {
        void CheckPin(PinRef pin)
        {
            if (!parts.TryGet(pin.PartId, out var part))
                throw new ModLoadException(tech.Source, $"'{tech.Id}' expects connections for the unknown part '{pin.PartId}'.");
            if (pin.Pin < 1 || pin.Pin > part.Data.Pins.Count)
                throw new ModLoadException(tech.Source, $"'{tech.Id}' expects connections for the unknown pin {pin.Pin} of '{pin.PartId}', which has {part.Data.Pins.Count}.");
        }

        CheckPin(expected.Plus);
        CheckPin(expected.Minus);
        foreach (var pin in expected.Pins)
        {
            CheckPin(pin.Pin);
            foreach (var link in pin.All)
            {
                if (link.Through is not null && !parts.TryGet(link.Through, out _))
                    throw new ModLoadException(tech.Source, $"'{tech.Id}' expects '{pin.Pin}' through the unknown part '{link.Through}'.");
                foreach (var target in link.To)
                {
                    if (target.Kind == ConnectionTargetKind.Pin)
                        CheckPin(target.Pin);
                }
            }
        }
    }

    private static IReadOnlyList<string> Prerequisites(
        TechData tech, List<TechData> techs, PartRegistry parts, Dictionary<string, ValidationInstance> validations)
    {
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

        if (tech.ExpectedConnections is { } expected)
            CheckExpectedConnections(tech, expected, parts);

        var prerequisites = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var condition in tech.UnlockConditions)
        {
            switch (condition)
            {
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
            if (validations.TryGetValue(condition.ValidationKey, out var instance)
                && !instance.Validation.Metrics.Any(metric => metric.Id == condition.Metric))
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
