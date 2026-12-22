namespace RetroComputer.Game;

/// <summary>
/// Which success condition of a tech: the metric of a validation it is on. A tech has at most one on each, so it names
/// the condition among the tech's, whatever its threshold. Not a record, which is the value a metric took.
/// </summary>
/// <param name="Validation">The validation's key: <c>core.nop</c>, or its id and the values it was given (<see cref="SuccessCondition.ValidationKey"/>).</param>
/// <param name="Metric">The metric's id: <c>work-units-per-second</c>.</param>
public readonly record struct SuccessConditionId(string Validation, string Metric)
{
    /// <summary>Orders conditions by validation, then metric, ordinally.</summary>
    public static IComparer<SuccessConditionId> Comparer { get; } = Comparer<SuccessConditionId>.Create(static (a, b) =>
    {
        var byValidation = string.CompareOrdinal(a.Validation, b.Validation);
        return byValidation != 0 ? byValidation : string.CompareOrdinal(a.Metric, b.Metric);
    });

    /// <inheritdoc/>
    public override string ToString() => $"{Validation}.{Metric}";
}

/// <summary>What a career kept of one tech's success conditions: which are met. The one place that says so.</summary>
public interface IMetConditions
{
    /// <summary>Whether the success condition is met.</summary>
    bool IsMet(SuccessConditionId condition);
}
