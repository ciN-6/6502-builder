using System.Text.Json;
using System.Text.Json.Serialization;

namespace RetroComputer.Game.Mods;

// The shapes of a mod's files, read with System.Text.Json's source generation. Members are camelCase in
// the files; a member the shape does not know is an error, so a typo never passes silently.

/// <summary><c>mod.json</c>.</summary>
internal sealed class ManifestFile
{
    public required string Id { get; init; }

    public required string Version { get; init; }

    public required string Contract { get; init; }

    public List<string>? Dependencies { get; init; }

    public string? Assembly { get; init; }

    public string? Class { get; init; }
}

/// <summary>A part, <c>parts/*.json</c>.</summary>
internal sealed class PartFile
{
    public required string Id { get; init; }

    public required string NameKey { get; init; }

    public string? Class { get; init; }

    public decimal Price { get; init; }

    public required PackageFile Package { get; init; }

    public List<PinFile>? Pins { get; init; }

    public List<GradeFile>? Grades { get; init; }

    public List<ControlFile>? Controls { get; init; }

    public List<string>? VisualChannels { get; init; }

    public List<ReadingFieldFile>? Reading { get; init; }

    public List<HoleFile>? Holes { get; init; }

    public List<HoleGroupFile>? HoleGroups { get; init; }

    /// <summary>Whether it is equipment, bought once at a grade and kept.</summary>
    public bool Equipment { get; init; }

    /// <summary>Its pins joined by metal inside it, always or while a control is on.</summary>
    public List<ContactFile>? Contacts { get; init; }

    /// <summary>The resistors between its pins.</summary>
    public List<ResistorFile>? Resistors { get; init; }

    /// <summary>Its analog elements.</summary>
    public List<AnalogElementFile>? AnalogElements { get; init; }

    /// <summary>Its non-volatile memory, for a chip such as an EEPROM.</summary>
    public ContentFile? Content { get; init; }

    public SocketFile? Socket { get; init; }

    /// <summary>What it is when it is a supply.</summary>
    public SupplyFile? Supply { get; init; }

    public List<ProbeFile>? Probes { get; init; }

    public DecouplingFile? Decoupling { get; init; }
}

/// <summary>A supply: a name, the most current it stands and the current it carries shorted.</summary>
internal sealed class SupplyFile
{
    public required string NameKey { get; init; }

    public required double MaxAmperes { get; init; }

    public required double ShortCircuitAmperes { get; init; }
}

internal sealed class SocketFile
{
    public required int Pins { get; init; }

    public required string Width { get; init; }

    public required int XMils { get; init; }

    public required int YMils { get; init; }
}

internal sealed class ContentFile
{
    /// <summary>How many bytes it holds.</summary>
    public int Size { get; init; }

    /// <summary>What each byte of an erased chip holds, 0 to 255; <c>$FF</c> by default.</summary>
    public int Erased { get; init; } = 0xFF;
}

internal sealed class ContactFile
{
    public required List<int> Pins { get; init; }

    /// <summary>The switch or push-button that makes it; none for a contact always made.</summary>
    public string? Control { get; init; }
}

internal sealed class ResistorFile
{
    /// <summary>Its two ends.</summary>
    public required List<int> Pins { get; init; }

    public required double Ohms { get; init; }

    /// <summary>The most power it stands, in watts; none for one that never burns out.</summary>
    public double? MaxWatts { get; init; }
}

/// <summary>An analog element: a <c>source</c> on one pin, a <c>one-way</c> one between two, or a <c>variable-resistor</c> a knob sets.</summary>
internal sealed class AnalogElementFile
{
    public required string Kind { get; init; }

    /// <summary>Its pin for a source; its anode, then its cathode for a one-way element.</summary>
    public required List<int> Pins { get; init; }

    /// <summary>For a source, its conductance.</summary>
    public double? Siemens { get; init; }

    /// <summary>For a source, its equivalent voltage; for a one-way element, its threshold.</summary>
    public double? Volts { get; init; }

    /// <summary>For a variable resistor, the knob that sets it.</summary>
    public string? Control { get; init; }

    /// <summary>For a variable resistor, its resistance with the knob at its first position.</summary>
    public double? OhmsAtFirstStop { get; init; }

    /// <summary>For a variable resistor, its resistance with the knob at its last position.</summary>
    public double? OhmsAtLastStop { get; init; }

    /// <summary>For a one-way element, its internal resistance.</summary>
    public double? Ohms { get; init; }

    /// <summary>The key of its translated name; none when the part's says enough.</summary>
    public string? NameKey { get; init; }

    /// <summary>The most current it stands, in amperes; none for one that never burns out.</summary>
    public double? MaxAmperes { get; init; }
}

internal sealed class PackageFile
{
    public required string Kind { get; init; }

    public int? Pins { get; init; }

    public string? Width { get; init; }

    /// <summary>For a DIP that lacks some legs, the pins that have one.</summary>
    public List<int>? Legs { get; init; }

    /// <summary>For two leads, how many pin pitches apart they reach at most.</summary>
    public int? MaxSpan { get; init; }

    /// <summary>For a wire, how many conductors it has; 1 when absent. Read as a number, so a fraction is refused.</summary>
    public int? Conductors { get; init; }

    /// <summary>For an instrument's board, how wide it is, in thousandths of an inch.</summary>
    public int? WidthMils { get; init; }

    /// <summary>For an instrument's board, how high it is, in thousandths of an inch.</summary>
    public int? HeightMils { get; init; }

    /// <summary>For an instrument's board, the headers its pins are in.</summary>
    public List<HeaderFile>? Headers { get; init; }

    /// <summary>For a pattern, where each pin stands from pin 1, in thousandths of an inch.</summary>
    public List<OffsetFile>? Offsets { get; init; }

    /// <summary>For a pattern, the rectangle its body covers, from pin 1.</summary>
    public BoundsFile? Body { get; init; }
}

internal sealed class OffsetFile
{
    public required int XMils { get; init; }

    public required int YMils { get; init; }
}

internal sealed class HeaderFile
{
    public required int XMils { get; init; }

    public required int YMils { get; init; }

    public required string Direction { get; init; }

    public required List<int> Pins { get; init; }
}

internal sealed class ProbeFile
{
    public required string Id { get; init; }

    public required string NameKey { get; init; }

    /// <summary>The number of the pin that is its tip.</summary>
    public required int Tip { get; init; }

    public required int Ground { get; init; }
}

internal sealed class PinFile
{
    public required string Name { get; init; }

    public required string Kind { get; init; }

    /// <summary>For an output, its internal resistance; 0, the default, for a perfect one.</summary>
    public double OutputOhms { get; init; }

    /// <summary>For an output, how long its edges last; 0, the default, when the part says nothing of it.</summary>
    public double EdgeNanoseconds { get; init; }

    /// <summary>For a pin that acts on an edge, the voltages it crosses.</summary>
    public EdgeFile? Edge { get; init; }
}

internal sealed class EdgeFile
{
    public required double LowVolts { get; init; }

    public required double HighVolts { get; init; }
}

internal sealed class DecouplingFile
{
    /// <summary>The numbers of the pins of its two leads.</summary>
    public required List<int> Pins { get; init; }

    public required int ReachMils { get; init; }
}

internal sealed class GradeFile
{
    public required string Id { get; init; }

    public required string NameKey { get; init; }

    public decimal Price { get; init; }

    public List<GradeQuantityFile>? Quantities { get; init; }

    public List<SelectorLimitFile>? SelectorLimits { get; init; }

    /// <summary>The holes of the part at this grade, replacing its own.</summary>
    public List<HoleFile>? Holes { get; init; }

    /// <summary>The hole groups of the part at this grade, replacing its own.</summary>
    public List<HoleGroupFile>? HoleGroups { get; init; }

    /// <summary>What the part is at this grade when it is a supply.</summary>
    public SupplyFile? Supply { get; init; }
}

/// <summary>
/// A hole group: an array of hole names, or an object with those names (<c>holes</c>) and the level the group is held
/// at (<c>level</c>: <c>five-volts</c> or <c>ground</c>).
/// </summary>
[JsonConverter(typeof(HoleGroupFileConverter))]
internal sealed class HoleGroupFile
{
    public required List<string> Holes { get; init; }

    public string? Level { get; init; }
}

internal sealed class HoleGroupFileConverter : JsonConverter<HoleGroupFile>
{
    public override HoleGroupFile Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.StartArray)
            return new HoleGroupFile { Holes = ReadNames(ref reader) };

        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("A hole group is an array of hole names or an object with holes and level.");

        List<string>? holes = null;
        string? level = null;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            var name = reader.GetString();
            reader.Read();
            switch (name)
            {
                case "holes": holes = ReadNames(ref reader); break;
                case "level": level = reader.GetString(); break;
                default: reader.Skip(); break;
            }
        }
        return new HoleGroupFile { Holes = holes ?? throw new JsonException("A hole group object lists its holes."), Level = level };
    }

    public override void Write(Utf8JsonWriter writer, HoleGroupFile value, JsonSerializerOptions options) =>
        throw new NotSupportedException();

    private static List<string> ReadNames(ref Utf8JsonReader reader)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
            throw new JsonException("The holes of a group are an array of names.");
        var names = new List<string>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            names.Add(reader.GetString() ?? throw new JsonException("A hole name is a string."));
        return names;
    }
}

internal sealed class GradeQuantityFile
{
    public required string Id { get; init; }

    public required double Value { get; init; }

    public required string Unit { get; init; }
}

internal sealed class SelectorLimitFile
{
    public required string Control { get; init; }

    public required int Positions { get; init; }
}

internal sealed class ControlFile
{
    public required string Id { get; init; }

    public required string NameKey { get; init; }

    public required string Kind { get; init; }

    public List<string>? Positions { get; init; }

    /// <summary>For a knob, how many positions it turns through.</summary>
    public int? KnobPositions { get; init; }

    /// <summary>What it is set to when the part is placed; 0 when absent.</summary>
    public int? Initial { get; init; }

    /// <summary>Where it lies on the part, in thousandths of an inch from the part's origin.</summary>
    public BoundsFile? Bounds { get; init; }
}

internal sealed class BoundsFile
{
    public required double X { get; init; }

    public required double Y { get; init; }

    public required double Width { get; init; }

    public required double Height { get; init; }
}

internal sealed class ReadingFieldFile
{
    public required string Id { get; init; }

    public required string Kind { get; init; }

    public required int Length { get; init; }
}

internal sealed class HoleFile
{
    public required string Name { get; init; }

    public required int XMils { get; init; }

    public required int YMils { get; init; }
}

/// <summary>A tech, <c>techs/*.json</c>.</summary>
internal sealed class TechFile
{
    public required string Id { get; init; }

    public required string NameKey { get; init; }

    public List<UnlockConditionFile>? UnlockConditions { get; init; }

    public decimal Money { get; init; }

    public List<string>? Panels { get; init; }

    public double? SimulationSpeedCeiling { get; init; }

    public List<SuccessConditionFile>? SuccessConditions { get; init; }

    public List<string>? Hints { get; init; }

    public List<UnlockedPartFile>? UnlockedParts { get; init; }

    public List<PartCountFile>? PartsToPlace { get; init; }

    public ExpectedConnectionsFile? ExpectedConnections { get; init; }
}

/// <summary>The <c>expectedConnections</c> of a tech: its two rails, and the pins it declares.</summary>
internal sealed class ExpectedConnectionsFile
{
    public required RailsFile Rails { get; init; }

    public required List<ExpectedPinFile> Pins { get; init; }
}

/// <summary>The pins whose Nets are the rails: <c>part-id/pin</c>.</summary>
internal sealed class RailsFile
{
    public required string Plus { get; init; }

    public required string Minus { get; init; }
}

/// <summary>A pin and the links it needs, all together.</summary>
internal sealed class ExpectedPinFile
{
    public required string Pin { get; init; }

    public required List<ExpectedLinkFile> All { get; init; }
}

/// <summary>A link: any one of <c>to</c> (<c>"+"</c>, <c>"-"</c> or <c>part-id/pin</c>), perhaps through a part.</summary>
internal sealed class ExpectedLinkFile
{
    public required List<string> To { get; init; }

    public string? Through { get; init; }
}

/// <summary>An unlock condition: the tech that must have succeeded.</summary>
internal sealed class UnlockConditionFile
{
    public required string Succeeded { get; init; }
}

/// <summary>
/// A success condition: a metric of a validation reaching a threshold. What else it says are the values of the
/// validation's parameters, by name.
/// </summary>
internal sealed class SuccessConditionFile
{
    public required string Validation { get; init; }

    public required string Metric { get; init; }

    public required double Threshold { get; init; }

    /// <summary>Every other member: the parameters of the validation, checked against what it declares.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Parameters { get; set; }
}

internal sealed class UnlockedPartFile
{
    public required string Part { get; init; }

    public string? Grade { get; init; }

    public required string Sale { get; init; }
}

/// <summary>A part and how many of it, among a tech's parts to place.</summary>
internal sealed class PartCountFile
{
    public required string Part { get; init; }

    public required int Count { get; init; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(ManifestFile))]
[JsonSerializable(typeof(PartFile))]
[JsonSerializable(typeof(TechFile))]
internal sealed partial class ModFilesContext : JsonSerializerContext;
