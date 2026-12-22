using System.Text.Json.Nodes;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The first part of <em>A ROM full of instructions</em>, with the core mod: the tech unlocks on the first record of NOP,
/// and a 28C256 filled with <c>$EA</c> takes the place of the resistors of <em>A hard-wired NOP</em> (scenarios, stage 2,
/// steps 1 to 5). The test puts the EEPROM in the reference build of <em>A hard-wired NOP</em>
/// (<c>ReferenceBuilds/hard-wired-nop</c>) as a save would: the eight resistors out, the EEPROM across the groove at
/// columns 45 to 58, VCC and WE to the + rail, GND, OE and CE to the − rail, A0–A14 and D0–D7 wired to the processor's,
/// and its bytes in the file; then a 74HC00 that maps it to <c>$8000</c>–<c>$FFFF</c> (step 2.2), and a 65C22 on a
/// second breadboard that answers from <c>$6000</c> to <c>$7FFF</c> (steps 2.8 to 2.11).
/// </summary>
public sealed class RomFullOfInstructionsTests : IDisposable
{
    private const string TechId = "core.rom-full-of-instructions";
    private const int Button = 6, Rom = 90, Programmer = 91, Nand = 92, SecondBoard = 93, Via = 94, Arduino = 7;
    private const long Millisecond = 1_000_000;
    private const string ReferenceCareer = "hard-wired-nop", RomCareer = "rom";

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

    /// <summary>
    /// The 74HC00 across the groove at columns 31 to 37, powered, its fourth gate an inverter: the processor's A15
    /// (pin 25, strip 25 of rows a–e) into pins 12 and 13, pin 11 to the EEPROM's CE in place of the − rail.
    /// </summary>
    private static readonly (string From, string To)[] DecoderWires =
    [
        ("a31", "tp33"), ("j37", "bn33"), ("b25", "a33"), ("b33", "a32"), ("a34", "a53"),
    ];

    /// <summary>
    /// The 65C22 on the second breadboard, columns 10 to 29 as the processor on the first, and its wires: its supply
    /// from the second board's rails, joined to the first's; the third gate of the 74HC00, A15 inverted (4Y, strip 34)
    /// and A14 (strip 26) into pins 9 and 10, pin 8 (strip 37) to CS2B; A13 (strip 27) to CS1; R/W (strip 16), the clock
    /// (strip 13), the reset line (strip 10) and D0–D7 (strips 17 to 24); A0–A3 (pins 9 to 12, f18 to f21) to RS0–RS3.
    /// </summary>
    private static readonly (int FromBoard, string From, int ToBoard, string To)[] ViaWires =
    [
        (SecondBoard, "j29", SecondBoard, "bp30"), (SecondBoard, "j10", SecondBoard, "bn30"),
        (SecondBoard, "bp1", 1, "tp40"), (SecondBoard, "bn1", 1, "tn40"),
        (1, "b34", 1, "a36"), (1, "c26", 1, "a35"), (1, "a37", SecondBoard, "a27"), (1, "c27", SecondBoard, "a26"),
        (1, "b16", SecondBoard, "a28"), (1, "c13", SecondBoard, "a25"), (1, "a10", SecondBoard, "a16"),
        (1, "c17", SecondBoard, "a17"), (1, "c18", SecondBoard, "a18"), (1, "c19", SecondBoard, "a19"), (1, "c20", SecondBoard, "a20"),
        (1, "c21", SecondBoard, "a21"), (1, "c22", SecondBoard, "a22"), (1, "c23", SecondBoard, "a23"), (1, "c24", SecondBoard, "a24"),
        (1, "i18", SecondBoard, "a12"), (1, "i19", SecondBoard, "a13"), (1, "i20", SecondBoard, "a14"), (1, "i21", SecondBoard, "a15"),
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
    public void The_success_of_Bus_monitor_unlocks_the_tech_which_pays_50_and_adds_no_copy_to_the_inventory()
    {
        var career = _data.LoadCareer(ReferenceCareer, CoreMod.Loaded.Parts);
        var before = (career.Money, Wires: career.Inventory.Count("core.wire"), Boards: career.Inventory.Count("core.breadboard"));
        Assert.DoesNotContain(TechId, career.UnlockedTechs);

        var events = RunAfterReset(career);

        Assert.True(career.RecordsOf("core.hard-wired-nop")[NopRecord] > 0);
        // The same trial makes A hard-wired NOP succeed: one event says both, for one announcement.
        Assert.Contains(
            new TechUnlocked(TechId, "core.tech.rom-full-of-instructions", new TechSucceeded("core.hard-wired-nop", "core.tech.hard-wired-nop")), events);
        Assert.Empty(events.OfType<TechSucceeded>());
        Assert.Contains(TechId, career.UnlockedTechs);
        Assert.Equal(before.Money.Cents + 5000, career.Money.Cents);
        Assert.Equal(0, career.Inventory.Count("core.at28c256"));
        Assert.Equal(before.Wires, career.Inventory.Count("core.wire"));
        Assert.Equal(before.Boards, career.Inventory.Count("core.breadboard"));
    }

    [Fact]
    public void Filled_with_EA_and_always_selected_the_EEPROM_gives_the_processor_EAEA_as_its_vector_and_NOPs_to_run()
    {
        CopyReference(RomCareer, workbench => WithRom(workbench, Filled(0xEA)));
        var career = _data.LoadCareer(RomCareer, CoreMod.Loaded.Parts);

        var events = RunAfterReset(career);

        // The judge saw the reset read the vector at $FFFC and $FFFD, jump to it, and fetch $EA every two cycles: 16 NOPs
        // of two cycles at 10 Hz, 3.2 simulated seconds.
        Assert.Equal(5, career.RecordsOf("core.hard-wired-nop")[NopRecord], 6);
        Assert.Empty(events.OfType<Rejected>());
        Assert.Empty(events.OfType<ShortCircuit>());
    }

    [Fact]
    public void An_EEPROM_left_erased_gives_FFFF_as_the_vector_and_no_NOP_to_run()
    {
        CopyReference(RomCareer, workbench => WithRom(workbench, content: null));
        var career = _data.LoadCareer(RomCareer, CoreMod.Loaded.Parts);

        RunAfterReset(career);

        Assert.False(career.RecordsOf("core.hard-wired-nop").ContainsKey(NopRecord));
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

        loop.Send(new MovePart(7, Rom, default, holes));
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
        Assert.True(career.RecordsOf("core.hard-wired-nop")[NopRecord] > 0);
    }

    [Fact]
    public void With_A15_inverted_onto_CE_the_EEPROM_answers_from_8000_to_FFFF_only_and_the_write_to_6000_meets_no_short_circuit()
    {
        // Step 2.2 under the first program of step 2.7, then a read of $0000: A9 42, 8D 00 60, AD 00 00, 4C 00 80.
        var content = Filled(0xEA);
        content[0x7FFC] = 0x00;
        content[0x7FFD] = 0x80;
        byte[] program = [0xA9, 0x42, 0x8D, 0x00, 0x60, 0xAD, 0x00, 0x00, 0x4C, 0x00, 0x80];
        program.CopyTo(content, 0);
        CopyReference(RomCareer, workbench => WithDecoder(WithRom(workbench, content)));
        var career = _data.LoadCareer(RomCareer, CoreMod.Loaded.Parts);
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);
        var data = new Dictionary<int, List<int>>();

        var events = RunAfterReset(loop, clock, firstCommand: 1, snapshot =>
        {
            var address = AddressBus(snapshot);
            if (address is 0x0000 or 0x8000 or 0x8005)
            {
                if (!data.TryGetValue(address, out var seen)) data[address] = seen = [];
                seen.Add(DataBus(snapshot));
            }
        });

        Assert.Empty(events.OfType<Rejected>());
        Assert.Empty(events.OfType<ShortCircuit>());
        // At $8000 and on, the EEPROM drives its bytes from $0000 and on.
        Assert.All(data[0x8000], value => Assert.Equal(0xA9, value));
        Assert.All(data[0x8005], value => Assert.Equal(0xAD, value));
        // At $0000, nothing answers: the data bus floats, where an EEPROM always selected would drive $A9.
        Assert.All(data[0x0000], value => Assert.Equal(-1, value));
    }

    [Fact]
    public void Wired_at_6000_the_65C22_takes_FF_into_DDRB_then_55_into_ORB_and_port_B_carries_55()
    {
        // Steps 2.2 to 2.11 under LDA #$FF, STA $6002, LDA #$55, STA $6000, then JMP to itself.
        var content = Filled(0xEA);
        content[0x7FFC] = 0x00;
        content[0x7FFD] = 0x80;
        byte[] program = [0xA9, 0xFF, 0x8D, 0x02, 0x60, 0xA9, 0x55, 0x8D, 0x00, 0x60, 0x4C, 0x0A, 0x80];
        program.CopyTo(content, 0);
        CopyReference(RomCareer, workbench => WithVia(WithDecoder(WithRom(workbench, content))));
        var career = _data.LoadCareer(RomCareer, CoreMod.Loaded.Parts);
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);
        var addresses = new HashSet<int>();
        Snapshot? last = null;

        var events = RunAfterReset(loop, clock, firstCommand: 1, snapshot =>
        {
            addresses.Add(AddressBus(snapshot));
            last = snapshot;
        });

        Assert.Empty(events.OfType<Rejected>());
        Assert.Empty(events.OfType<ShortCircuit>());
        Assert.Contains(0x6002, addresses);
        Assert.Contains(0x6000, addresses);
        // PB0–PB7, read on their Nets: $55, PB0 first at 1.
        Assert.Equal(0x55, PortB(last!));
    }

    [Fact]
    public void With_CE_tied_low_the_first_program_writes_to_6000_against_the_EEPROM_s_EA_and_the_Arduino_does_not_read_42()
    {
        var writes = RunFirstProgramWatchedByArduino(decoded: false, out var events);

        // The processor writes at $6000, but the EEPROM, always selected, drives $EA against its $42: the workbench says so.
        Assert.NotEmpty(writes);
        Assert.All(writes, write => Assert.Equal(0x6000, write.Address));
        Assert.NotEmpty(events.OfType<ShortCircuit>());
        // $42 is %01000010 and $EA %11101010: D7, D5 and D3 are disputed and read as chance has it, so the byte is not reliably
        // $42. The lines on which both agree (D6, D4, D2, D1, D0) stay as they are.
        Assert.All(writes, write => Assert.Equal(0x42 & ~0xA8, write.Data & ~0xA8));
        Assert.Contains(writes, write => write.Data != 0x42);
    }

    [Fact]
    public void With_A15_inverted_onto_CE_the_Arduino_reads_W_6000_42_and_no_short_circuit_happens()
    {
        var writes = RunFirstProgramWatchedByArduino(decoded: true, out var events);

        Assert.NotEmpty(writes);
        Assert.All(writes, write => Assert.Equal((0x6000, 0x42), write));
        Assert.Empty(events.OfType<ShortCircuit>());
    }

    /// <summary>
    /// The first program of step 12, A9 42 / 8D 00 60, its reset vector at $8000, on the reference build, whose Arduino
    /// logs the cycles, run for 6 seconds after the reset. Gives the write cycles
    /// the Arduino logged, and the events.
    /// </summary>
    private (int Address, int Data)[] RunFirstProgramWatchedByArduino(bool decoded, out List<GameEvent> events)
    {
        var content = Filled(0xEA);
        content[0x7FFC] = 0x00;
        content[0x7FFD] = 0x80;
        byte[] program = [0xA9, 0x42, 0x8D, 0x00, 0x60];
        program.CopyTo(content, 0);
        CopyReference(RomCareer, workbench => decoded ? WithDecoder(WithRom(workbench, content)) : WithRom(workbench, content));
        var career = _data.LoadCareer(RomCareer, CoreMod.Loaded.Parts);
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);
        var writes = new List<(int, int)>();
        var seen = 0;

        events = RunAfterReset(loop, clock, firstCommand: 1, snapshot =>
        {
            var part = snapshot.Topology.Parts.Single(each => each.Part.Id == Arduino);
            var reading = snapshot.Readings.Slice(part.ReadingOffset, part.Data.Reading!.Size);
            var layout = part.Data.Reading;
            var count = (int)reading[layout.Offset("count")];
            for (var k = seen; k < count; k++)
            {
                if ((int)reading[layout.Offset("rw") + k] == 0)
                    writes.Add(((int)reading[layout.Offset("address") + k], (int)reading[layout.Offset("data") + k]));
            }
            seen = count;
        });
        return [.. writes];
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

    /// <summary>The byte on the processor's D0–D7 in a snapshot, its lines read as they are; −1 while one is not driven strong.</summary>
    private static int DataBus(Snapshot snapshot)
    {
        var cpu = snapshot.Topology.Parts.Single(part => part.Part.PartId == "core.w65c02s");
        var value = 0;
        for (var line = 0; line < 8; line++)
        {
            var pin = cpu.Data.Pins.Single(each => each.Name == $"D{line}").Number;
            var level = snapshot.NetValues[cpu.NetOfPin[pin - 1]];
            if (level == NetValue.Strong1) value |= 1 << line;
            else if (level != NetValue.Strong0) return -1;
        }
        return value;
    }

    /// <summary>The build with the 74HC00 in, decoding A15 onto the EEPROM's CE in place of its tie to the − rail.</summary>
    internal static JsonObject WithDecoder(JsonObject workbench)
    {
        var wires = workbench["wires"]!.AsArray();
        wires.Remove(wires.Single(wire => (string?)wire!["to"]!["plugs"]![0]!["hole"] == "tn31" && (string?)wire["from"]!["plugs"]![0]!["hole"] == "a53"));

        Assert.True(CoreMod.Loaded.Parts.TryGet("core.74hc00", out var nand));
        var pins = new JsonArray();
        for (var pin = 1; pin <= 14; pin++)
            pins.Add(new JsonObject { ["pin"] = pin, ["holder"] = 1, ["hole"] = pin <= 7 ? $"f{30 + pin}" : $"e{45 - pin}" });
        workbench["parts"]!.AsArray().Add(new JsonObject
        {
            ["id"] = Nand, ["part"] = "core.74hc00", ["shape"] = ShapeFingerprint.Of(nand.Data), ["x"] = 0, ["y"] = 0, ["pins"] = pins,
        });

        var shape = ShapeFingerprint.Of(CoreMod.Loaded.Parts.Parts.Single(part => part.Data.Id == "core.wire").Data);
        for (var i = 0; i < DecoderWires.Length; i++)
        {
            wires.Add(new JsonObject
            {
                ["id"] = 200 + i, ["part"] = "core.wire", ["shape"] = shape,
                ["from"] = End(1, DecoderWires[i].From),
                ["to"] = End(1, DecoderWires[i].To),
            });
        }
        return workbench;
    }

    /// <summary>The byte on the 65C22's PB0–PB7 in a snapshot, read on their Nets; −1 while one is not driven strong.</summary>
    private static int PortB(Snapshot snapshot)
    {
        var via = snapshot.Topology.Parts.Single(part => part.Part.PartId == "core.w65c22");
        var value = 0;
        for (var line = 0; line < 8; line++)
        {
            var pin = via.Data.Pins.Single(each => each.Name == $"PB{line}").Number;
            var level = snapshot.NetValues[via.NetOfPin[pin - 1]];
            if (level == NetValue.Strong1) value |= 1 << line;
            else if (level != NetValue.Strong0) return -1;
        }
        return value;
    }

    /// <summary>The build with a second breadboard below the first, the 65C22 on it, wired at <c>$6000</c>.</summary>
    internal static JsonObject WithVia(JsonObject workbench)
    {
        var parts = workbench["parts"]!.AsArray();
        var board = parts.Single(part => (int)part!["id"]! == 1)!.DeepClone().AsObject();
        board["id"] = SecondBoard;
        board["y"] = 2500;
        parts.Add(board);

        Assert.True(CoreMod.Loaded.Parts.TryGet("core.w65c22", out var via));
        var pins = new JsonArray();
        for (var pin = 1; pin <= 40; pin++)
            pins.Add(new JsonObject { ["pin"] = pin, ["holder"] = SecondBoard, ["hole"] = pin <= 20 ? $"f{9 + pin}" : $"e{50 - pin}" });
        parts.Add(new JsonObject
        {
            ["id"] = Via, ["part"] = "core.w65c22", ["shape"] = ShapeFingerprint.Of(via.Data), ["x"] = 0, ["y"] = 2500, ["pins"] = pins,
        });

        var wires = workbench["wires"]!.AsArray();
        var shape = ShapeFingerprint.Of(CoreMod.Loaded.Parts.Parts.Single(part => part.Data.Id == "core.wire").Data);
        for (var i = 0; i < ViaWires.Length; i++)
        {
            var (fromBoard, from, toBoard, to) = ViaWires[i];
            wires.Add(new JsonObject
            {
                ["id"] = 300 + i, ["part"] = "core.wire", ["shape"] = shape,
                ["from"] = End(fromBoard, from),
                ["to"] = End(toBoard, to),
            });
        }
        return workbench;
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

    internal static byte[] Filled(byte value)
    {
        var bytes = new byte[32768];
        Array.Fill(bytes, value);
        return bytes;
    }

    /// <summary>The reference build with the resistors out and the EEPROM in, holding the bytes given or erased.</summary>
    internal static JsonObject WithRom(JsonObject workbench, byte[]? content)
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
                ["from"] = End(1, RomWires[i].From),
                ["to"] = End(1, RomWires[i].To),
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

    /// <summary>One end of a wire in the save file: a single plug in a hole.</summary>
    private static JsonObject End(int part, string hole) =>
        new() { ["plugs"] = new JsonArray(new JsonObject { ["part"] = part, ["hole"] = hole }) };
}
