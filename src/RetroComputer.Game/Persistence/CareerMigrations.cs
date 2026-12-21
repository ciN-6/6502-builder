using System.Text.Json.Nodes;

namespace RetroComputer.Game.Persistence;

/// <summary>The migrations of <c>career.json</c>, oldest first (<see cref="SaveSchema"/>).</summary>
public static class CareerMigrations
{
    /// <summary>
    /// Version 1 to 2: each copy of a part keeps its grade. The inventory, a count by part id, becomes a list of copies by
    /// part and grade; the grade the career owned of each piece of equipment (<c>equipmentGrades</c>) goes, and the copies
    /// of that equipment in the inventory take it. Every other copy stays without a grade, which loading reads as the
    /// part's first grade for a part that has grades, as the copies of the old inventory were placed at.
    /// </summary>
    public static JsonObject OneGradePerCopy(JsonObject file)
    {
        ArgumentNullException.ThrowIfNull(file);

        var grades = file["equipmentGrades"] as JsonObject;
        file.Remove("equipmentGrades");
        if (file["inventory"] is not JsonObject inventory)
            return file;

        var copies = new JsonArray();
        foreach (var (partId, count) in inventory)
        {
            var entry = new JsonObject { ["part"] = partId };
            if (grades?[partId] is JsonValue grade)
                entry["grade"] = grade.DeepClone();
            entry["count"] = count?.DeepClone();
            copies.Add(entry);
        }
        file["inventory"] = copies;
        return file;
    }
}
