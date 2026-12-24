using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using RetroComputer.Game;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// A reference build made from the one of the tech before it: what it takes away, what it places and wires, what it sets,
/// and the program it burns. The committed files of <c>ReferenceBuilds/&lt;career&gt;</c> are exactly what <see cref="Derive"/>
/// gives; run the tests with <c>WRITE_REFERENCE_BUILDS=1</c> to write them again after changing a recipe, then build once
/// more so that they are copied beside the tests.
/// </summary>
internal sealed record ReferenceBuildRecipe
{
    /// <summary>The career it gives, and the one it starts from.</summary>
    public required string Career { get; init; }

    public required string From { get; init; }

    /// <summary>The tech it is the build of, unlocked in the career.</summary>
    public required string Tech { get; init; }

    /// <summary>The success conditions of the tech before, met in the career: each validation key and its metric.</summary>
    public IReadOnlyList<(string Tech, string Validation, string Metric, double Value)> Met { get; init; } = [];

    /// <summary>Parts and wires of the build before that this one takes away, by id.</summary>
    public IReadOnlyList<int> Removed { get; init; } = [];

    /// <summary>Pins of parts of the build before moved to another hole, such as the ends of an oscilloscope's probes.</summary>
    public IReadOnlyList<(int Part, int Pin, int Holder, string Hole)> Moved { get; init; } = [];

    /// <summary>Wires of the build before whose first end is plugged into another hole.</summary>
    public IReadOnlyList<(int Wire, int Holder, string Hole)> Replugged { get; init; } = [];

    public IReadOnlyList<Placed> Parts { get; init; } = [];

    public IReadOnlyList<Wired> Wires { get; init; } = [];

    public IReadOnlyList<(int Part, string Control, int Value)> Controls { get; init; } = [];

    /// <summary>The program of the EEPROM, from the one of the build before; <see langword="null"/> keeps it.</summary>
    public Func<string, string>? Program { get; init; }

    /// <summary>A part planted on a breadboard: the holes of its pins (of its legs, for a DIP with some missing), in the order the part lists them.</summary>
    public sealed record Placed(int Id, string Part, int X, int Y, int Holder, string[] Holes, string? Grade = null);

    /// <summary>A wire between two holes of breadboards.</summary>
    public sealed record Wired(int Id, int FromPart, string FromHole, int ToPart, string ToHole);

    private const int Rom = LcdTechBench.Rom;

    /// <summary>The career file and the workbench file the recipe gives.</summary>
    public (JsonObject Career, JsonObject Workbench) Derive()
    {
        var career = Read(From, "career.json");
        var workbench = Read(From, "workbenches", "main.json");

        var unlocked = career["unlockedTechs"]!.AsArray().Select(tech => (string)tech!).Append(Tech).Distinct().Order(StringComparer.Ordinal);
        career["unlockedTechs"] = new JsonArray([.. unlocked.Select(tech => (JsonNode)tech)]);
        foreach (var (tech, validation, metric, value) in Met)
        {
            var records = career["records"]!.AsObject();
            records[tech] ??= new JsonObject { ["met"] = new JsonObject(), ["values"] = new JsonObject() };
            records[tech]!["met"]![validation] = new JsonArray(metric);
            records[tech]!["values"]![validation] = new JsonObject { [metric] = value };
        }

        var parts = workbench["parts"]!.AsArray();
        var wires = workbench["wires"]!.AsArray();
        var controls = workbench["controls"]!.AsArray();
        foreach (var id in Removed)
        {
            var array = parts.Any(part => (int)part!["id"]! == id) ? parts : wires;
            array.Remove(array.Single(each => (int)each!["id"]! == id));
            foreach (var control in controls.Where(control => (int)control!["part"]! == id).ToList())
                controls.Remove(control);
        }

        if (Program is not null)
        {
            var rom = parts.Single(part => (int)part!["id"]! == Rom)!;
            var source = Program(((string)rom["source"]!).ReplaceLineEndings("\n"));
            using var bench = new LcdTechBench(Tech, From, LcdOnTheBuild.Eight2);
            rom["content"] = Convert.ToBase64String(bench.Assemble(source));
            rom["source"] = source;
        }

        foreach (var (id, number, holder, hole) in Moved)
        {
            var planted = parts.Single(part => (int)part!["id"]! == id)!["pins"]!.AsArray().Single(pin => (int)pin!["pin"]! == number)!;
            planted["holder"] = holder;
            planted["hole"] = hole;
        }

        foreach (var (id, holder, hole) in Replugged)
            wires.Single(wire => (int)wire!["id"]! == id)!["from"] = End(holder, hole);

        foreach (var placed in Parts)
        {
            var node = new JsonObject { ["id"] = placed.Id, ["part"] = placed.Part };
            if (placed.Grade is not null)
                node["grade"] = placed.Grade;
            node["shape"] = Shape(placed.Part, placed.Grade);
            node["x"] = placed.X;
            node["y"] = placed.Y;
            // A DIP with missing legs plants only those it has.
            var data = Registered(placed.Part).Data;
            var numbers = (data.Package is DipPackage { Legs: { } legs } ? legs : data.Pins.Select(pin => pin.Number)).ToArray();
            Assert.Equal(numbers.Length, placed.Holes.Length);
            node["pins"] = new JsonArray([.. placed.Holes.Select((hole, index) =>
                (JsonNode)new JsonObject { ["pin"] = numbers[index], ["holder"] = placed.Holder, ["hole"] = hole })]);
            parts.Add(node);
        }

        foreach (var wire in Wires)
        {
            wires.Add(new JsonObject
            {
                ["id"] = wire.Id,
                ["part"] = "core.wire",
                ["shape"] = Shape("core.wire", null),
                ["from"] = End(wire.FromPart, wire.FromHole),
                ["to"] = End(wire.ToPart, wire.ToHole),
            });
        }

        // A control the file leaves out reads as 0: the parts placed here are set as the Shop's copy would arrive.
        foreach (var placed in Parts)
        {
            foreach (var control in Registered(placed.Part).Data.Controls.Where(control => control.InitialValue != 0))
                controls.Add(new JsonObject { ["part"] = placed.Id, ["control"] = control.Id, ["value"] = control.InitialValue });
        }

        foreach (var (part, control, value) in Controls)
        {
            foreach (var old in controls.Where(each => (int)each!["part"]! == part && (string)each["control"]! == control).ToList())
                controls.Remove(old);
            controls.Add(new JsonObject { ["part"] = part, ["control"] = control, ["value"] = value });
        }

        return (career, workbench);

        static JsonObject End(int part, string hole) => new() { ["plugs"] = new JsonArray(new JsonObject { ["part"] = part, ["hole"] = hole }) };
    }

    /// <summary>Writes the files in the sources, beside this file, when the environment asks for it.</summary>
    public void WriteIfAsked([CallerFilePath] string here = "")
    {
        if (Environment.GetEnvironmentVariable("WRITE_REFERENCE_BUILDS") != "1")
            return;
        var folder = Path.Combine(Path.GetDirectoryName(here)!, "ReferenceBuilds", Career);
        Directory.CreateDirectory(Path.Combine(folder, "workbenches"));
        var (career, workbench) = Derive();
        var options = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        var indented = new JsonSerializerOptions(options) { WriteIndented = true };
        File.WriteAllText(Path.Combine(folder, "career.json"), career.ToJsonString(indented));
        File.WriteAllText(Path.Combine(folder, "workbenches", "main.json"), workbench.ToJsonString(options));
    }

    private static string Shape(string partId, string? grade) => ShapeFingerprint.Of(Registered(partId).Data, grade);

    private static RegisteredPart Registered(string partId)
    {
        Assert.True(CoreMod.Loaded.Parts.TryGet(partId, out var part));
        return part;
    }

    public static JsonObject Read(string career, params string[] file) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine([AppContext.BaseDirectory, "ReferenceBuilds", career, .. file])))!.AsObject();
}
