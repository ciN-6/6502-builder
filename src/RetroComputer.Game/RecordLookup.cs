namespace RetroComputer.Game;

/// <summary>What the records say of a validation or a tech: whether it succeeded, read from them and never stored.</summary>
internal static class RecordLookup
{
    /// <summary>Whether the validation has a record, for any of its metrics: it succeeded, for good.</summary>
    public static bool HasRecord(this IReadOnlyDictionary<RecordId, double> records, string validationId)
    {
        foreach (var record in records.Keys)
        {
            if (record.Validation == validationId)
                return true;
        }
        return false;
    }

    /// <summary>Whether the tech has succeeded: it has validations, and each has a record. A tech without one never does.</summary>
    public static bool HasSucceeded(this IReadOnlyDictionary<RecordId, double> records, TechData tech)
    {
        if (tech.Validations.Count == 0)
            return false;
        foreach (var validation in tech.Validations)
        {
            if (!records.HasRecord(validation))
                return false;
        }
        return true;
    }
}
