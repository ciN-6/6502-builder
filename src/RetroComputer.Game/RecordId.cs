namespace RetroComputer.Game;

/// <summary>Which record: a metric of a validation.</summary>
/// <param name="Validation">The validation's key: <c>core.nop</c>, or its id and the values it was given (<see cref="SuccessCondition.ValidationKey"/>).</param>
/// <param name="Metric">The metric's id: <c>work-units-per-second</c>.</param>
public readonly record struct RecordId(string Validation, string Metric)
{
    /// <summary>Orders records by validation, then metric, ordinally.</summary>
    public static IComparer<RecordId> Comparer { get; } = Comparer<RecordId>.Create(static (a, b) =>
    {
        var byValidation = string.CompareOrdinal(a.Validation, b.Validation);
        return byValidation != 0 ? byValidation : string.CompareOrdinal(a.Metric, b.Metric);
    });

    /// <inheritdoc/>
    public override string ToString() => $"{Validation}.{Metric}";
}
