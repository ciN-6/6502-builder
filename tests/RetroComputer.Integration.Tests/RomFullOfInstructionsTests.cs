using System.Text.Json.Nodes;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The first part of <em>A ROM full of instructions</em>, with the core mod: the tech unlocks on the first record of NOP,
/// and a 28C256 filled with <c>$EA</c> takes the place of the resistors of <em>Bus monitor</em> (scenarios, stage 2,
/// steps 1 to 5). The test puts the EEPROM in the reference build of <em>Bus monitor</em>
/// (<c>ReferenceBuilds/bus-monitor</c>) as a save would: the eight resistors out, the EEPROM across the groove at
/// columns 45 to 58, VCC and WE to the + rail, GND, OE and CE to the − rail, A0–A14 and D0–D7 wired to the processor's,
/// and its bytes, which no command writes yet, in the file.
/// </summary>
public sealed class RomFullOfInstructionsTests : IDisposable
{
    private const string TechId = "core.rom-full-of-instructions";
    private const int Button = 6, Rom = 90, Programmer = 91;
    private const long Millisecond = 1_000_000;
    private const string ReferenceCareer = "bus-monitor", RomCareer = "rom";

    private static readonly RecordId NopRecord = new("core.nop", "work-units-per-second");

    /// <summary>The resistors that hard-wire <c>$EA</c> in the reference build.</summary>
    private static readonly int[] Resistors = [80, 81, 82, 83, 84, 85, 86, 87];

    /// <summary>The wires from the processor's strips to the EEPROM's, and the EEPROM's to the rails, by hole.</summary>
    private static readonly (string From, string To)[] RomWires =
    [
        // A0–A11: the processor's pins 9 to 20, f18 to f29, to the EEPROM's.
        ("g18", "g54"), ("g19", "g53"), ("g20", "g52"), ("g21", "g51"), ("g22", "g50"), ("g23", "g49"),
        ("g24", "g48"), ("g25", "g47"), ("g26", "d48"), ("g27", "d49"), ("g28", "d52"), ("g29", "d50"),
        // A12–A14: pins 22 to 24, e28 to e26.
        ("b28", "g46"), ("b27", "d47"), ("b26", "g45"),
        // D0–D7: pins 33 to 26, e17 to e24.
        ("b17", "g55"), ("b18", "g56"), ("b19", "g57"), ("b20", "d58"), ("b21", "d57"), ("b22", "d56"), ("b23", "d55"), ("b24", "d54"),
        // VCC and WE high; GND, OE and CE low.
        ("a45", "tp30"), ("a46", "tp31"), ("j58", "bn30"), ("a51", "tn30"), ("a53", "tn31"),
    ];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly DataFolder _data;

    public RomFullOfInstructionsTests()
    {
        _data = new DataFolder(_folder);
        CopyReference(ReferenceCareer, workbench => workbench);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void The_first_record_of_NOP_unlocks_the_tech_which_pays_50_and_hands_out_a_28C256_60_wires_and_a_breadboard()
    {
        var career = _data.LoadCareer(ReferenceCareer, CoreMod.Loaded.Parts);
        var before = (career.Money, Wires: career.Inventory.Count("core.wire"), Boards: career.Inventory.Count("core.breadboard"));
        Assert.DoesNotContain(TechId, career.UnlockedTechs);

        var events = RunAfterReset(career);

        Assert.True(career.Records[NopRecord] > 0);
        Assert.Contains(new TechUnlocked(TechId, "core.tech.rom-full-of-instructions"), events);
        Assert.Contains(TechId, career.UnlockedTechs);
        Assert.Equal(before.Money.Cents + 5000, career.Money.Cents);
        Assert.Equal(1, career.Inventory.Count("core.at28c256"));
        Assert.Equal(before.Wires + 60, career.Inventory.Count("core.wire"));
        Assert.Equal(before.Boards + 1, career.Inventory.Count("core.breadboard"));
    }

    [Fact]
    public void Filled_with_EA_and_always_selected_the_EEPROM_gives_the_processor_EAEA_as_its_vector_and_NOPs_to_run()
    {
        CopyReference(RomCareer, workbench => WithRom(workbench, Filled(0xEA)));
        var career = _data.LoadCareer(RomCareer, CoreMod.Loaded.Parts);

        var events = RunAfterReset(career);

        // The judge saw the reset read the vector at $FFFC and $FFFD, jump to it, and fetch $EA every two cycles: 16 NOPs
        // of two cycles at 10 Hz, 3.2 simulated seconds.
        Assert.Equal(5, career.Records[NopRecord], 6);
        Assert.Empty(events.OfType<Rejected>());
        Assert.Empty(events.OfType<ShortCircuit>());
    }

    [Fact]
    public void An_EEPROM_left_erased_gives_FFFF_as_the_vector_and_no_NOP_to_run()
    {
        CopyReference(RomCareer, workbench => WithRom(workbench, content: null));
        var career = _data.LoadCareer(RomCareer, CoreMod.Loaded.Parts);

        RunAfterReset(career);

        Assert.False(career.Records.ContainsKey(NopRecord));
    }

    [Fact]
    public void The_EEPROM_s_bytes_survive_power_off_and_make_the_round_trip_of_the_save()
    {
        var content = Filled(0xEA);
        content[0x7FFC] = 0x00;
        content[0x7FFD] = 0x80;
        content[0x0000] = 0xA9;
        content[0x0001] = 0x42;
        CopyReference(RomCareer, workbench => WithRom(workbench, content));

        using (var client = new FakeClient(CoreMod.Loaded, career: null, _data))
        {
            client.Send(id => new OpenCareer(id, RomCareer));
            client.Send(id => new SetPower(id, On: true));
            client.WaitForAllCommands(snapshot => snapshot.SimulatedTime > 0);
            client.Send(id => new SetPower(id, On: false));
            client.Send(id => new SetPower(id, On: true));
            client.WaitForAllCommands(snapshot => snapshot.IsPowered);
            Assert.Empty(client.Events.OfType<Rejected>());
        }

        // Quitting saved the career.
        var saved = _data.LoadCareer(RomCareer, CoreMod.Loaded.Parts);
        Assert.Equal(content, saved.MainWorkbench.Build.Content(Rom).ToArray());
    }

    [Fact]
    public void Written_by_the_programmer_from_an_image_of_EA_with_0080_at_7FFC_the_EEPROM_gives_the_processor_8000_as_its_vector()
    {
        CopyReference(RomCareer, workbench => WithProgrammer(WithRom(workbench, content: null)));
        var career = _data.LoadCareer(RomCareer, CoreMod.Loaded.Parts);
        var holes = career.MainWorkbench.Build.Parts.Single(part => part.Id == Rom).PlantedPins;
        var image = Filled(0xEA);
        image[0x7FFC] = 0x00;
        image[0x7FFD] = 0x80;

        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);
        loop.Send(new MoveChipToProgrammer(1, Rom, Programmer));
        loop.Send(new FillEditorImage(2, 0xEA));
        loop.Send(new WriteEditorBytes(3, 0x7FFC, [0x00, 0x80]));
        loop.Send(new WriteChipFromEditor(4, Programmer));
        loop.Send(new FillEditorImage(5, 0x00));
        loop.Send(new ReadChipToEditor(6, Programmer));
        loop.RunSlice();

        // "Read chip → Editor" gives back the image written.
        Assert.Equal(image, career.Editor.Bytes.ToArray());
        Assert.Equal(image, career.MainWorkbench.Build.Content(Rom).ToArray());

        loop.Send(new MoveChipFromProgrammer(7, Programmer, default, holes));
        var addresses = new HashSet<int>();
        var events = RunAfterReset(loop, clock, firstCommand: 8, snapshot => addresses.Add(AddressBus(snapshot)));

        Assert.Empty(events.OfType<Rejected>());
        Assert.Empty(events.OfType<ShortCircuit>());
        // The reset reads the vector at $FFFC and $FFFD, then the processor fetches at $8000 and on, never at $EAEA.
        Assert.Contains(0xFFFC, addresses);
        Assert.Contains(0xFFFD, addresses);
        Assert.Contains(0x8000, addresses);
        Assert.Contains(0x8001, addresses);
        Assert.DoesNotContain(0xEAEA, addresses);
        Assert.True(career.Records[NopRecord] > 0);
    }

    /// <summary>The address the processor drives on A0–A15 in a snapshot, its lines read as they are; −1 while one floats.</summary>
    private static int AddressBus(Snapshot snapshot)
    {
        var cpu = snapshot.Topology.Parts.Single(part => part.Part.PartId == "core.w65c02s");
        var address = 0;
        for (var line = 0; line < 16; line++)
        {
            var pin = cpu.Data.Pins.Single(each => each.Name == $"A{line}").Number;
            var value = snapshot.NetValues[cpu.NetOfPin[pin - 1]];
            if (value == NetValue.Strong1) address |= 1 << line;
            else if (value != NetValue.Strong0) return -1;
        }
        return address;
    }

    /// <summary>
    /// Runs the career on a logic loop driven by hand, with the seed 42: the reset pressed from 200 to 500 ms, then 6
    /// simulated seconds at the reference build's 10 Hz. Gives the events.
    /// </summary>
    private static List<GameEvent> RunAfterReset(Career career)
    {
        var clock = new HandClock();
        return RunAfterReset(new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs), clock, firstCommand: 1);
    }

    /// <summary>The same on a loop already made, its commands numbered from <paramref name="firstCommand"/>, each snapshot seen.</summary>
    private static List<GameEvent> RunAfterReset(LogicLoop loop, HandClock clock, long firstCommand, Action<Snapshot>? seen = null)
    {
        loop.Send(new SetPower(firstCommand, On: true));
        loop.RunSlice();
        var events = new List<GameEvent>();
        long simulated = 0;
        while (simulated < 6_500 * Millisecond)
        {
            if (simulated == 200 * Millisecond) loop.Send(new SetControl(firstCommand + 1, Button, "press", 1));
            if (simulated == 500 * Millisecond) loop.Send(new SetControl(firstCommand + 2, Button, "press", 0));
            clock.Advance(TimeSpan.FromMilliseconds(4));
            loop.RequestSnapshot();
            loop.RunSlice();
            Assert.True(loop.TryTakeSnapshot(out var snapshot));
            seen?.Invoke(snapshot);
            simulated = snapshot.SimulatedTime;
            while (loop.TryTakeEvent(out var gameEvent))
                events.Add(gameEvent);
        }
        return events;
    }

    private static byte[] Filled(byte value)
    {
        var bytes = new byte[32768];
        Array.Fill(bytes, value);
        return bytes;
    }

    /// <summary>The reference build with the resistors out and the EEPROM in, holding the bytes given or erased.</summary>
    private static JsonObject WithRom(JsonObject workbench, byte[]? content)
    {
        var parts = workbench["parts"]!.AsArray();
        foreach (var resistor in parts.Where(part => Resistors.Contains((int)part!["id"]!)).ToList())
            parts.Remove(resistor);

        Assert.True(CoreMod.Loaded.Parts.TryGet("core.at28c256", out var rom));
        var pins = new JsonArray();
        for (var pin = 1; pin <= 28; pin++)
            pins.Add(new JsonObject { ["pin"] = pin, ["holder"] = 1, ["hole"] = pin <= 14 ? $"f{44 + pin}" : $"e{73 - pin}" });
        var placed = new JsonObject
        {
            ["id"] = Rom, ["part"] = "core.at28c256", ["shape"] = ShapeFingerprint.Of(rom.Data), ["x"] = 0, ["y"] = 0, ["pins"] = pins,
        };
        if (content is not null)
            placed["content"] = Convert.ToBase64String(content);
        parts.Add(placed);

        var wires = workbench["wires"]!.AsArray();
        var shape = ShapeFingerprint.Of(CoreMod.Loaded.Parts.Parts.Single(part => part.Data.Id == "core.wire").Data);
        for (var i = 0; i < RomWires.Length; i++)
        {
            wires.Add(new JsonObject
            {
                ["id"] = 100 + i, ["part"] = "core.wire", ["shape"] = shape,
                ["from"] = new JsonObject { ["part"] = 1, ["hole"] = RomWires[i].From },
                ["to"] = new JsonObject { ["part"] = 1, ["hole"] = RomWires[i].To },
            });
        }
        return workbench;
    }

    /// <summary>The build with the programmer placed beside the breadboard, its socket empty.</summary>
    private static JsonObject WithProgrammer(JsonObject workbench)
    {
        Assert.True(CoreMod.Loaded.Parts.TryGet("core.programmer", out var programmer));
        workbench["parts"]!.AsArray().Add(new JsonObject
        {
            ["id"] = Programmer, ["part"] = "core.programmer", ["shape"] = ShapeFingerprint.Of(programmer.Data), ["x"] = 7000, ["y"] = 0,
        });
        return workbench;
    }

    /// <summary>Copies the reference build's career into the data folder under an id, its workbench changed as given.</summary>
    private void CopyReference(string careerId, Func<JsonObject, JsonObject> change)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", ReferenceCareer);
        var folder = Path.GetDirectoryName(_data.CareerFile(careerId))!;
        Directory.CreateDirectory(Path.Combine(folder, "workbenches"));
        File.Copy(Path.Combine(source, "career.json"), _data.CareerFile(careerId), overwrite: true);
        var workbench = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "workbenches", "main.json")))!.AsObject();
        File.WriteAllText(_data.WorkbenchFile(careerId, "main"), change(workbench).ToJsonString());
    }

    /// <summary>A real clock moved by hand.</summary>
    private sealed class HandClock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddTicks(_ticks);

        public void Advance(TimeSpan time) => _ticks += time.Ticks;
    }
}
