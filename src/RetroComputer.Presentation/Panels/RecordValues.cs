using System.Collections.Immutable;
using RetroComputer.Game;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Panels;

/// <summary>How the panels write the values of a validation's metrics: its records and its thresholds.</summary>
internal static class RecordValues
{
    /// <summary>A value of a metric, written as the metric says: whole numbers with no decimals, others with two.</summary>
    public static string Value(Localizer localizer, TechTree techs, string validationKey, string metricId, double value)
    {
        var decimals = value == Math.Floor(value) ? 0 : 2;
        var metric = techs.TryGetValidation(validationKey, out var validation) ? validation.Metrics.FirstOrDefault(m => m.Id == metricId) : null;
        return metric is null
            ? localizer.FormatNumber(value, decimals) + " " + metricId
            : localizer.Format(new Message(metric.ValueKey, MessageArgument.Number("value", value, decimals)));
    }

    /// <summary>The records of a tech on a validation (by its key), one per metric that has one, in the order the validation lists its metrics.</summary>
    public static IReadOnlyList<string> Of(Localizer localizer, TechTree techs, string validationKey, IValidation validation, ImmutableSortedDictionary<RecordId, double> records)
    {
        var values = new List<string>();
        foreach (var metric in validation.Metrics)
        {
            if (records.TryGetValue(new RecordId(validationKey, metric.Id), out var value))
                values.Add(Value(localizer, techs, validationKey, metric.Id, value));
        }
        return values;
    }
}
