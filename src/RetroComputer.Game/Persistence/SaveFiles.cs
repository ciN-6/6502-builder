using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using RetroComputer.Game.Drawers;

namespace RetroComputer.Game.Persistence;

// The shapes of the saved files, read and written with System.Text.Json's source generation. Members are
// camelCase in the files; a member the shape does not know is an error, so a file another game wrote is never
// half read. The schemaVersion member is handled by VersionedFile, not by these shapes.

/// <summary><c>&lt;data&gt;/saves/&lt;career&gt;/career.json</c>: the rules state of a career.</summary>
internal sealed class CareerFile
{
    /// <summary>What kind of game it is: <c>career</c>.</summary>
    public required string Mode { get; init; }

    public DateTimeOffset SavedAt { get; init; }

    /// <summary>In cents.</summary>
    public long Money { get; init; }

    /// <summary>The copies in the inventory, by part then grade.</summary>
    public List<InventoryCopiesFile>? Inventory { get; init; }

    public List<string>? UnlockedTechs { get; init; }

    /// <summary>For each tech with a success condition met, what it kept of its conditions.</summary>
    public SortedDictionary<string, TechRecordsFile>? Records { get; init; }

    /// <summary>Where the panels of its drawers sit; none for the default arrangement.</summary>
    public List<DrawerFile>? Drawers { get; init; }

    /// <summary>What its Instruction panel shows; none until the view says.</summary>
    public InstructionPanelFile? InstructionPanel { get; init; }

    /// <summary>What its Datasheet shows; none until the view says.</summary>
    public DatasheetPanelFile? DatasheetPanel { get; init; }

    /// <summary>What its Opcode sheet shows; none until the view says.</summary>
    public OpcodeSheetPanelFile? OpcodeSheetPanel { get; init; }

    /// <summary>The Editor's image, its 32 KiB in base 64; none while it is erased.</summary>
    public string? Editor { get; init; }

    /// <summary>The Editor's assembly source; none while it is empty.</summary>
    public string? EditorSource { get; init; }

    /// <summary>Whether the Editor's source and image no longer match; none while they do.</summary>
    public bool? EditorOutOfDate { get; init; }

    /// <summary>The ids of its workbenches, each saved in <c>workbenches/&lt;id&gt;.json</c>.</summary>
    public List<string>? Workbenches { get; init; }
}

/// <summary>What a career kept of one tech's success conditions.</summary>
internal sealed class TechRecordsFile
{
    /// <summary>The success conditions met: for each validation, the metrics.</summary>
    public SortedDictionary<string, List<string>>? Met { get; init; }

    /// <summary>The records: for each validation, the value of each of its metrics over the trial that met a condition.</summary>
    public SortedDictionary<string, SortedDictionary<string, double>>? Values { get; init; }

    /// <summary>What a career kept of a tech, written by validation.</summary>
    public static TechRecordsFile Of(TechRecords kept)
    {
        var met = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var condition in kept.Met)
        {
            if (!met.TryGetValue(condition.Validation, out var metrics))
                met[condition.Validation] = metrics = [];
            metrics.Add(condition.Metric);
        }
        var values = new SortedDictionary<string, SortedDictionary<string, double>>(StringComparer.Ordinal);
        foreach (var (record, value) in kept.Values)
        {
            if (!values.TryGetValue(record.Validation, out var metrics))
                values[record.Validation] = metrics = new SortedDictionary<string, double>(StringComparer.Ordinal);
            metrics[record.Metric] = value;
        }
        return new TechRecordsFile { Met = met, Values = values };
    }

    /// <summary>Gives the career back what it kept of the tech.</summary>
    public void RestoreTo(Career career, string techId)
    {
        foreach (var (validation, metrics) in Met ?? [])
        {
            foreach (var metric in metrics)
                career.RestoreConditionMet(techId, new SuccessConditionId(validation, metric));
        }
        foreach (var (validation, metrics) in Values ?? [])
        {
            foreach (var (metric, value) in metrics)
                career.RestoreRecord(techId, new RecordId(validation, metric), value);
        }
    }
}

/// <summary>The copies of a part at one grade in the inventory.</summary>
internal sealed class InventoryCopiesFile
{
    /// <summary>The part's namespaced id: <c>core.clock-module</c>.</summary>
    public required string Part { get; init; }

    /// <summary>The grade's id; none for a part without grades.</summary>
    public string? Grade { get; init; }

    public int Count { get; init; }
}

internal sealed class InstructionPanelFile
{
    /// <summary>The tech whose explanation it shows; none while it shows none.</summary>
    public string? ShownTech { get; init; }

    /// <summary>The techs still marked as new; none while no tech is.</summary>
    public List<string>? NewTechs { get; init; }

    /// <summary>For each tech, the ranks of its open sections; none while no tech has an entry.</summary>
    public Dictionary<string, List<int>>? OpenSections { get; init; }
}

internal sealed class DatasheetPanelFile
{
    /// <summary>The part whose datasheet it shows; none while it shows none.</summary>
    public string? ShownPart { get; init; }
}

internal sealed class OpcodeSheetPanelFile
{
    /// <summary>The processor whose instruction set it shows; none while it shows none.</summary>
    public string? Processor { get; init; }

    /// <summary>How the player reads it.</summary>
    public OpcodeSheetMode Mode { get; init; }
}

internal sealed class DrawerFile
{
    public required DrawerSide Side { get; init; }

    public List<TabGroupFile>? Groups { get; init; }

    public bool IsOpen { get; init; }

    public double Size { get; init; }
}

internal sealed class TabGroupFile
{
    public List<string>? Panels { get; init; }

    public string? ActivePanel { get; init; }

    public double Share { get; init; }
}

/// <summary>
/// <c>&lt;data&gt;/saves/&lt;career&gt;/workbenches/&lt;id&gt;.json</c>: a build as placed, powered off (ADR-0005),
/// and the workbench's last seed.
/// </summary>
internal sealed class WorkbenchFile
{
    public ulong? LastSeed { get; init; }

    public List<PlacedPartFile>? Parts { get; init; }

    public List<PlacedWireFile>? Wires { get; init; }

    public List<ControlValueFile>? Controls { get; init; }
}

internal sealed class PlacedPartFile
{
    public int Id { get; init; }

    /// <summary>The part's namespaced id: <c>core.w65c02s</c>.</summary>
    public required string Part { get; init; }

    public string? Grade { get; init; }

    /// <summary>The part's shape fingerprint when it was placed (<see cref="ShapeFingerprint"/>).</summary>
    public required string Shape { get; init; }

    public int X { get; init; }

    public int Y { get; init; }

    public List<PlantedPinFile>? Pins { get; init; }

    /// <summary>Its Orientation, in degrees clockwise: 90, 180 or 270; none for 0.</summary>
    public int? Orientation { get; init; }

    /// <summary>The id of the part whose socket holds it, apart from the circuit, such as the programmer's; none in the circuit.</summary>
    public int? Socket { get; init; }

    /// <summary>
    /// The bytes of a chip with non-volatile memory, in base 64, as many as its part's content holds; none for an erased
    /// chip and for a part with no content.
    /// </summary>
    public string? Content { get; init; }

    /// <summary>The Editor's source the chip was written with by the programmer; none for a chip never written with one.</summary>
    public string? Source { get; init; }

    /// <summary>Whether that source no longer matched the bytes written; none while it did.</summary>
    public bool? SourceOutOfDate { get; init; }

    /// <summary>The numbers of its elements that burnt out; none for an intact part. The overload under way is never saved.</summary>
    public List<int>? Burnt { get; init; }

    /// <summary>The Name the player gave it, as typed (never translated); none for a part with none, and in every file saved before Names.</summary>
    public string? Name { get; init; }
}

internal sealed class PlantedPinFile
{
    public int Pin { get; init; }

    public int Holder { get; init; }

    public required string Hole { get; init; }
}

internal sealed class PlacedWireFile
{
    public int Id { get; init; }

    public required string Part { get; init; }

    public string? Grade { get; init; }

    public required string Shape { get; init; }

    public required WireEndFile From { get; init; }

    public required WireEndFile To { get; init; }

    public List<PointFile>? Bends { get; init; }
}

/// <summary>One end of a wire or cable: a row of plugs, one per conductor, and the Orientation of the end.</summary>
internal sealed class WireEndFile
{
    /// <summary>The plugs from plug 1, at least one.</summary>
    public required List<CircuitPointFile> Plugs { get; init; }

    /// <summary>Its Orientation, in degrees clockwise: 90, 180 or 270; none for 0.</summary>
    public int? Orientation { get; init; }
}

/// <summary>A hole of a part, or a pin of a part.</summary>
internal sealed class CircuitPointFile
{
    public int Part { get; init; }

    public string? Hole { get; init; }

    public int? Pin { get; init; }
}

internal sealed class PointFile
{
    public int X { get; init; }

    public int Y { get; init; }

    /// <summary>Set on a Bend that is a Corner; omitted otherwise.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Corner { get; init; }
}

internal sealed class ControlValueFile
{
    public int Part { get; init; }

    public required string Control { get; init; }

    public int Value { get; init; }
}

/// <summary><c>&lt;data&gt;/settings.json</c>, outside every career.</summary>
internal sealed class SettingsFile
{
    public string? Language { get; init; }

    public int? SaveIntervalMinutes { get; init; }

    public Dictionary<string, int>? PanelZooms { get; init; }

    public string? Palette { get; init; }

    public string? Display { get; init; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    UseStringEnumConverter = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(CareerFile))]
[JsonSerializable(typeof(WorkbenchFile))]
[JsonSerializable(typeof(SettingsFile))]
[JsonSerializable(typeof(JsonObject))]
internal sealed partial class SaveFilesContext : JsonSerializerContext;
