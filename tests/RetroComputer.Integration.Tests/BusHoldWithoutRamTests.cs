using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using static RetroComputer.Integration.Tests.LcdTechBench;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The 65C22 holds the last byte of the data bus. On the reference build of <em>Hello, world! on two lines</em> (the real
/// processor, the EEPROM, the 65C22 and the Arduino Mega, no RAM), a <c>jsr</c> writes its return address where nothing
/// answers and the <c>rts</c> that follows reads the stack back twice: each read gives the byte the processor last read,
/// the one after the <c>rts</c>, whatever the Seed.
/// </summary>
public sealed class BusHoldWithoutRamTests : IDisposable
{
    private const string Program = """
        PORTB = $6000

          .org $8000
        reset:
          jsr sub
          nop
        sub:
          rts
          sta PORTB
        stuck:
          jmp stuck

          .org $fffc
          .word reset
          .word $0000
        """;

    private const int Arduino = 7, RtsOpcode = 0x60, ByteAfterRts = 0x8D, SecondsToRun = 3;

    private readonly LcdTechBench _bench = new("core.hello-two-lines", "hello-two-lines", LcdOnTheBuild.Eight2);

    public void Dispose() => _bench.Dispose();

    private readonly record struct Cycle(int Address, int Data, int ReadWrite);

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(42UL)]
    [InlineData(1234UL)]
    [InlineData(987654321UL)]
    public void Without_RAM_the_rts_reads_the_byte_after_it_twice_and_the_Arduino_shows_it(ulong seed)
    {
        var cycles = Run(seed);

        var rts = cycles.FindIndex(cycle => cycle.Data == RtsOpcode && cycle.ReadWrite == 1 && cycle.Address == 0x8004);
        Assert.True(rts >= 0, Describe(cycles));
        // The processor reads the byte after the rts, then pulls the return address from the stack page.
        Assert.Equal(new Cycle(0x8005, ByteAfterRts, 1), cycles[rts + 1]);
        var pulls = cycles.Skip(rts + 2).Take(5).Where(cycle => cycle.Address >> 8 == 0x01).ToList();
        Assert.True(pulls.Count >= 2, Describe(cycles));
        Assert.True(pulls.All(cycle => (cycle.ReadWrite, cycle.Data) == (1, ByteAfterRts)), Describe(cycles.Skip(rts - 4).Take(16).ToList()));
        // It lands where the two bytes say: $8D8D, the processor's own plus-one step taking it on to $8D8E.
        var after = cycles.Skip(rts + 2).Where(cycle => cycle.Address >> 8 != 0x01).Take(2).Select(cycle => cycle.Address);
        Assert.Equal([0x8D8D, 0x8D8E], after);
    }

    [Fact]
    public void The_same_Seed_gives_the_same_cycles_every_time()
    {
        Assert.Equal(Run(7), Run(7));
    }

    private List<Cycle> Run(ulong seed)
    {
        var career = _bench.Load(Program, fastClock: true);
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => seed, CoreMod.Loaded.Techs);
        loop.Send(new SetPower(1, On: true));
        loop.RunSlice();
        var cycles = new List<Cycle>();
        var logged = 0;
        long simulated = 0;
        while (simulated < SecondsToRun * 1000 * Millisecond)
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
        string.Join(", ", cycles.Skip(Math.Max(0, cycles.Count - 40)).Select(cycle => $"{cycle.Address:X4} {cycle.Data:X2} {cycle.ReadWrite}"));
}
