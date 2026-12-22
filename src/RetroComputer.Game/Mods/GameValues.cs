using RetroComputer.Modding;

namespace RetroComputer.Game.Mods;

/// <summary>
/// The named values the game publishes from the data of every part and tech, which explanations and hints
/// insert by name (Docs/architecture.md, "A tech's explanation"). Each name starts with the part's or the
/// tech's id:
/// <list type="bullet">
/// <item><c>&lt;part&gt;.name</c>, <c>&lt;part&gt;.price</c>, <c>&lt;part&gt;.grade.&lt;grade&gt;.name</c>, <c>&lt;part&gt;.grade.&lt;grade&gt;.price</c>
/// and, for each quantity of a grade, <c>&lt;part&gt;.grade.&lt;grade&gt;.&lt;quantity&gt;</c> (a clock module's frequency);</item>
/// <item><c>&lt;tech&gt;.name</c>, <c>&lt;tech&gt;.money</c>, <c>&lt;tech&gt;.simulation-speed-ceiling</c>,
/// <c>&lt;tech&gt;.threshold.&lt;validation&gt;.&lt;metric&gt;</c> (a record threshold it waits for; the validation's id, and a rank from 2 on when the tech has the same metric of the validation under other values).</item>
/// </list>
/// </summary>
public static class GameValues
{
    /// <summary>Sets the values of every part of <paramref name="parts"/> and every tech of <paramref name="techs"/> into <paramref name="values"/>.</summary>
    public static void Publish(PartRegistry parts, TechTree techs, NamedValues values)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(techs);
        ArgumentNullException.ThrowIfNull(values);

        foreach (var part in parts.Parts)
        {
            var data = part.Data;
            values.Set(NamedValue.Key($"{data.Id}.name", data.NameKey));
            values.Set(NamedValue.Money($"{data.Id}.price", data.Price));
            foreach (var grade in data.Grades)
            {
                values.Set(NamedValue.Key($"{data.Id}.grade.{grade.Id}.name", grade.NameKey));
                values.Set(NamedValue.Money($"{data.Id}.grade.{grade.Id}.price", grade.Price));
                foreach (var quantity in grade.Quantities)
                    values.Set(NamedValue.Quantity($"{data.Id}.grade.{grade.Id}.{quantity.Id}", quantity.Value, quantity.Unit, Decimals(quantity.Value)));
            }
        }

        foreach (var tech in techs.Techs)
        {
            values.Set(NamedValue.Key($"{tech.Id}.name", tech.NameKey));
            values.Set(NamedValue.Money($"{tech.Id}.money", tech.Money));
            values.Set(NamedValue.Number($"{tech.Id}.simulation-speed-ceiling", tech.SimulationSpeedCeiling, Decimals(tech.SimulationSpeedCeiling)));
            var named = new HashSet<string>(StringComparer.Ordinal);
            foreach (var condition in tech.SuccessConditions)
            {
                // A name has no brace nor comma, so it holds the validation's id, not its values: a tech with the same
                // metric of one validation under several values names the later ones with their rank.
                var name = $"{tech.Id}.threshold.{condition.ValidationId}.{condition.Metric}";
                for (var rank = 2; !named.Add(name); rank++)
                    name = $"{tech.Id}.threshold.{condition.ValidationId}.{condition.Metric}.{rank}";
                values.Set(NamedValue.Number(name, condition.Threshold, Decimals(condition.Threshold)));
            }
        }
    }

    /// <summary>As many decimals as the number needs, up to three: <c>1500</c>, <c>0.5</c>.</summary>
    private static int Decimals(double value)
    {
        for (var decimals = 0; decimals < 3; decimals++)
        {
            if (Math.Round(value, decimals) == value)
                return decimals;
        }
        return 3;
    }
}
