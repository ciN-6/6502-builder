using System.Text.Json.Nodes;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using static RetroComputer.Integration.Tests.LcdTechBench;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The AS6C62256 on a reference build of its own (<c>ReferenceBuilds/ram-for-stack-74hc00</c>, the variant of the build of <em>RAM for the stack</em> with a free gate of the 74HC00): the build of <em>Subroutines and the
/// stack</em> with the RAM on a third breadboard, wired as the video does it: its address and data to the buses, OE to A14,
/// WE to R/W, and CE to a free gate of the 74HC00, which makes NAND(A15 inverted, the clock). The real processor, the EEPROM,
/// the 65C22 and the Arduino Mega run with it. Every run takes its Seed from the test and its time from a hand clock.
/// </summary>
public sealed class RamForStackBuildTests : IDisposable
{
    private const int Cpu = 3, Ram = 96, Gates = 92, Arduino = 7, Eeprom = 90, Via = 94;
    private const int Seconds = 1, RamCe = 20, RamOe = 22, RamWe = 27;
    private static readonly int[] RamAddress = [10, 9, 8, 7, 6, 5, 4, 3, 25, 24, 21, 23, 2, 26, 1], RamData = [11, 12, 13, 15, 16, 17, 18, 19];
    private const string Wired = "ram-for-stack-74hc00";

    /// <summary>A <c>jsr</c> and its <c>rts</c>, the stack pointer set first, and a <c>nop</c> where the call returns to.</summary>
    private const string Program = """
          .org $8000
        reset:
          ldx #$ff
          txs
          jsr sub
          nop
        stuck:
          jmp stuck
        sub:
          rts

          .org $fffc
          .word reset
          .word $0000
        """;

    private const int JsrAddress = 0x8003, SubAddress = 0x800A, NopAddress = 0x8006;
    private const int ReturnHigh = 0x80, ReturnLow = 0x05, NopOpcode = 0xEA, RtsOpcode = 0x60, JsrOpcode = 0x20;

    private static readonly ulong[] Seeds = [1, 2, 42, 1234, 987654321];

    private readonly LcdTechBench _bench = new("core.subroutines-and-stack", Wired, LcdOnTheBuild.Eight2);

    public void Dispose() => _bench.Dispose();

    private readonly record struct Cycle(int Address, int Data, int ReadWrite);

    [Fact]
    public void The_reference_build_wires_the_RAM_as_the_video_does()
    {
        var topology = Topology(seed: 1);
        var nets = (int part, int pin) => topology.Parts.Single(each => each.Part.Id == part).NetOfPin[pin - 1];

        // The CPU's A0 to A15 and D0 to D7 pins, by the RAM's own pin.
        int[] cpuAddress = [9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 22, 23, 24];
        int[] cpuData = [33, 32, 31, 30, 29, 28, 27, 26];
        for (var bit = 0; bit < 15; bit++)
        {
            Assert.True(nets(Cpu, cpuAddress[bit]) >= 0);
            Assert.Equal(nets(Cpu, cpuAddress[bit]), nets(Ram, RamAddress[bit]));
        }
        for (var bit = 0; bit < 8; bit++)
            Assert.Equal(nets(Cpu, cpuData[bit]), nets(Ram, RamData[bit]));
        Assert.Equal(nets(Cpu, 24), nets(Ram, RamOe));
        Assert.Equal(nets(Cpu, 34), nets(Ram, RamWe));
        Assert.Equal(nets(Cpu, 34), nets(Via, 22));

        // CE is the output of the first gate of the 74HC00, which takes A15 inverted (the EEPROM's CE) and the clock (PHI2).
        Assert.Equal(nets(Gates, 3), nets(Ram, RamCe));
        Assert.Equal(nets(Eeprom, RamCe), nets(Gates, 1));
        Assert.Equal(nets(Cpu, 37), nets(Gates, 2));
        Assert.NotEqual(nets(Cpu, 25), nets(Ram, RamCe));
    }

    [Fact]
    public void The_reference_build_is_the_one_of_Subroutines_and_the_stack_with_the_RAM_and_its_wires_added()
    {
        var before = Placed("subroutines-and-stack");
        var after = Placed(Wired);

        foreach (var (id, part) in before)
            Assert.Equal(part, after[id]);
        Assert.Equal("core.as6c62256", after[Ram]);
        Assert.Equal(["core.as6c62256", "core.breadboard", .. Enumerable.Repeat("core.wire", 30)], after.Where(pair => !before.ContainsKey(pair.Key)).Select(pair => pair.Value).Order());
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(42UL)]
    [InlineData(1234UL)]
    [InlineData(987654321UL)]
    public void A_jsr_then_an_rts_come_back_to_the_right_place_whatever_the_Seed(ulong seed)
    {
        var cycles = Run(seed);

        AssertReturns(cycles);
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(42UL)]
    public void Without_the_clock_in_CE_the_call_returns_just_the_same_in_the_game_as_decided(ulong seed)
    {
        // CE on A15 alone, low when A15 is: the gate's output wire leaves the strip of A15 instead.
        var cycles = Run(seed, change: workbench =>
        {
            var wire = workbench["wires"]!.AsArray().Single(wire => (string)wire!["from"]!["plugs"]![0]!["hole"]! == "g33")!;
            wire["from"]!["plugs"]![0]!["hole"] = "d25";
        });

        AssertReturns(cycles);
    }

    [Fact]
    public void Without_a_wire_on_its_data_pins_the_return_goes_wrong()
    {
        // Pulling the wire off DQ2 leaves the bit floating: the stack gives noise from the Seed, not the address written.
        var wrong = Seeds.Count(seed =>
        {
            var cycles = Run(seed, change: workbench =>
            {
                var wires = workbench["wires"]!.AsArray();
                // The thirteenth wire of the RAM: DQ2, pin 13.
                wires.Remove(wires.Single(wire => (int)wire!["id"]! == 900 + 12));
            });
            var rts = cycles.FindIndex(cycle => cycle == new Cycle(SubAddress, RtsOpcode, 1));
            return rts < 0 || cycles.Skip(rts).Take(8).All(cycle => cycle.Address != NopAddress);
        });

        Assert.True(wrong >= 1);
    }

    [Fact]
    public void The_same_Seed_gives_the_same_cycles_every_time_and_another_Seed_the_same_return()
    {
        Assert.Equal(Run(7), Run(7));
        AssertReturns(Run(8));
    }

    [Fact]
    public void The_contents_of_the_RAM_are_not_in_the_save_of_the_workbench_whatever_the_Seed()
    {
        var files = new List<string>();
        foreach (var seed in new ulong[] { 1, 2 })
        {
            var career = _bench.Load(Program, fastClock: true);
            var clock = new HandClock();
            var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => seed, CoreMod.Loaded.Techs);
            loop.Send(new SetPower(1, On: true));
            for (var slice = 0; slice < 20; slice++)
                Slice(loop, clock);
            var id = $"saved-{seed}";
            _bench.Data.SaveCareer(id, career, CoreMod.Loaded.Parts, DateTimeOffset.UnixEpoch);
            // The file keeps the Seed of the last power-on, and nothing else differs with it.
            files.Add(System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(_bench.Data.WorkbenchFile(id, "main")), "\"lastSeed\": \\d+", "\"lastSeed\": 0"));
        }

        Assert.Equal(files[0], files[1]);
        var workbench = JsonNode.Parse(files[0])!.AsObject();
        var ram = workbench["parts"]!.AsArray().Single(part => (int)part!["id"]! == Ram)!.AsObject();
        Assert.Equal(["id", "part", "pins", "shape", "x", "y"], ram.Select(property => property.Key).Order(StringComparer.Ordinal));
    }

    private static void AssertReturns(List<Cycle> cycles)
    {
        var jsr = cycles.FindIndex(cycle => cycle == new Cycle(JsrAddress, JsrOpcode, 1));
        Assert.True(jsr >= 0, Describe(cycles));
        // The call writes the address of its last byte: high byte first, at the top of the stack page.
        var pushed = cycles.Skip(jsr).Take(8).Where(cycle => cycle.ReadWrite == 0).ToList();
        Assert.Equal([new Cycle(0x01FF, ReturnHigh, 0), new Cycle(0x01FE, ReturnLow, 0)], pushed);

        var rts = cycles.FindIndex(cycle => cycle == new Cycle(SubAddress, RtsOpcode, 1));
        Assert.True(rts >= 0, Describe(cycles));
        // The return reads both back, then the processor lands on the byte after the call: the nop.
        var pulled = cycles.Skip(rts).Take(8).Where(cycle => cycle.Address >> 8 == 0x01).ToList();
        Assert.Contains(new Cycle(0x01FE, ReturnLow, 1), pulled);
        Assert.Contains(new Cycle(0x01FF, ReturnHigh, 1), pulled);
        Assert.Contains(new Cycle(NopAddress, NopOpcode, 1), cycles.Skip(rts).Take(10));
        Assert.DoesNotContain(cycles.Skip(rts).Take(10), cycle => cycle.Address == 0x8D8D);
    }

    private Topology Topology(ulong seed)
    {
        var career = _bench.Load(Program, fastClock: true);
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, new HandClock(), () => seed, CoreMod.Loaded.Techs);
        var snapshot = Slice(loop, new HandClock());
        return snapshot.Topology;
    }

    private List<Cycle> Run(ulong seed, Action<JsonObject>? change = null)
    {
        var career = _bench.Load(Program, fastClock: true, change);
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => seed, CoreMod.Loaded.Techs);
        loop.Send(new SetPower(1, On: true));
        loop.RunSlice();
        var cycles = new List<Cycle>();
        var logged = 0;
        long simulated = 0;
        while (simulated < Seconds * 1000 * Millisecond)
        {
            if (simulated == 200 * Millisecond) loop.Send(new SetControl(2, Button, "press", 1));
            if (simulated == 500 * Millisecond) loop.Send(new SetControl(3, Button, "press", 0));
            var snapshot = Slice(loop, clock);
            simulated = snapshot.SimulatedTime;
            logged = Collect(snapshot, logged, cycles);
        }
        return cycles;
    }

    /// <summary>Adds the cycles the Arduino logged since the last look, oldest first, and gives how many it has logged in all.</summary>
    private static int Collect(Snapshot snapshot, int logged, List<Cycle> cycles)
    {
        var part = snapshot.Topology.Parts.Single(each => each.Part.Id == Arduino);
        var reading = snapshot.Readings.Slice(part.ReadingOffset, part.Data.Reading!.Size);
        var layout = part.Data.Reading;
        var ring = layout.Fields.Single(field => field.Id == "address").Length;
        var count = (int)reading[layout.Offset("count")];
        Assert.True(count - logged <= ring, "The ring lost cycles between two looks.");
        for (var k = logged; k < count; k++)
        {
            var slot = k % ring;
            cycles.Add(new Cycle((int)reading[layout.Offset("address") + slot], (int)reading[layout.Offset("data") + slot], (int)reading[layout.Offset("rw") + slot]));
        }
        return count;
    }

    private static string Describe(List<Cycle> cycles) =>
        string.Join(", ", cycles.Take(60).Select(cycle => $"{cycle.Address:X4} {cycle.Data:X2} {cycle.ReadWrite}"));
}
