namespace RetroComputer.Game;

/// <summary>What the records say of a validation or a tech: whether it succeeded, read from them and never stored.</summary>
public static class RecordLookup
{
    /// <summary>Whether the validation has a record, for any of its metrics: it succeeded, for good.</summary>
    internal static bool HasRecordOfValidation(this IReadOnlyDictionary<RecordId, double> records, string validationId)
    {
        foreach (var record in records.Keys)
        {
            if (record.Validation == validationId)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Whether the tech has succeeded: it has validations, and each has a record. Read from the records, never stored; a
    /// tech without a validation never succeeds.
    /// </summary>
    public static bool HasSucceeded(this IReadOnlyDictionary<RecordId, double> records, TechData tech)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(tech);
        if (tech.Validations.Count == 0)
            return false;
        foreach (var validation in tech.Validations)
        {
            if (!records.HasRecordOfValidation(validation))
                return false;
        }
        return true;
    }
}
