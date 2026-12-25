using System.Reflection;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// Every reference build, run from power-on with the same Seed, goes through the same states whatever the engine does to
/// get there faster: a fingerprint of its nets, pins and readings, taken along the run, is the one frozen before the work
/// of the net resolution was reduced (ticket #430). A change that means to change behaviour states new values.
/// </summary>
/// <remarks>
/// The clock module, too slow to run many cycles, gives its place to a 1 MHz square wave. The run: the reset held 20 µs,
/// then 2 ms looked at every half period, then 80 ms looked at every 4 ms, a wire taken out and put back halfway, which
/// recompiles the build, and the reset pressed again after it.
/// The four builds with an oscilloscope took new values when its reading got the dip and grounding held with a capture
/// (ticket #421): with that part's reading left out, the fingerprints were the same before and after.
/// </remarks>
public sealed class ReferenceBuildFingerprintTests
{
    private const int Button = 6, Breadboard = 1, Rewired = 10, NewWire = 1_000_000;
    private const string ClockModule = "core.clock-module";

    public static TheoryData<string, ulong> Builds => new()
    {
        { "assembly", 0xE8FA40AC655042E7UL },
        { "clean-clock", 0x03CAC29B8DA5AB65UL },
        { "hard-wired-nop", 0x8EB00B8B01D6D6CBUL },
        { "hello-one-line", 0xD8645C87F0CFAD33UL },
        { "hello-two-lines", 0x1B6FA3DAB1309AC7UL },
        { "message-in-memory", 0xCD270E39F9A23134UL },
        { "quiet-power", 0x68EBC50D202F7B7EUL },
        { "ram-for-stack", 0x4D912CCE1F31EF02UL },
        { "ram-for-stack-74hc00", 0xF070B6B8C7A960ABUL },
        { "rom-full-of-instructions", 0x93CA5E160B00BAE6UL },
        { "rom-full-of-instructions-1g00", 0xA0089351F4C4B318UL },
        { "subroutines-and-stack", 0xCCA8F6C1646B2F40UL },
        { "waiting-on-lcd", 0x920E2E23D1C4C44AUL },
    };

    [Fact]
    public void Every_reference_build_has_its_fingerprint()
    {
        var folders = Directory.GetDirectories(Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds"))
            .Select(Path.GetFileName).Order(StringComparer.Ordinal);

        Assert.Equal(folders, Builds.Select(row => row.Data.Item1).Order(StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Builds))]
    public void The_reference_build_goes_through_the_same_states(string build, ulong expected)
    {
        var folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var actual = Run(build, new DataFolder(folder));

            Assert.True(expected == actual, $"{build}: 0x{actual:X16}UL");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static ulong Run(string build, DataFolder data)
    {
        var registry = new PartRegistry();
        foreach (var part in CoreMod.Loaded.Parts.Parts)
        {
            var registered = part;
            if (part.Data.Id == ClockModule)
                registry.Register(part.Data, () => new Oscillator());
            else
                registry.Register(part.Data, part.CreateChip() is null ? null : () => registered.CreateChip()!);
        }
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", build);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(build, "main"))!);
        File.Copy(Path.Combine(source, "career.json"), data.CareerFile(build));
        File.Copy(Path.Combine(source, "workbenches", "main.json"), data.WorkbenchFile(build, "main"));

        var clock = new TickClock();
        var loop = new LogicLoop(registry, data.LoadCareer(build, registry), clock, () => 42, CoreMod.Loaded.Techs);
        var fingerprint = new Fingerprint();
        var command = 0L;

        // One slice of the time given, its snapshot and the engine's state added to the fingerprint.
        Snapshot Step(long nanoseconds)
        {
            clock.Advance(nanoseconds);
            loop.RequestSnapshot();
            loop.RunSlice();
            Assert.True(loop.TryTakeSnapshot(out var snapshot));
            while (loop.TryTakeEvent(out var gameEvent))
                Assert.False(gameEvent is Rejected, gameEvent.ToString());
            fingerprint.Add(Engine(loop), snapshot);
            return snapshot;
        }

        void Press(int value) => loop.Send(new SetControl(++command, Button, "press", value));

        loop.Send(new SetPower(++command, On: true));
        Press(1);
        Step(0);
        Step(20_000);
        Press(0);
        for (var half = 0; half < 4_000; half++)
            Step(500);
        for (var slice = 0; slice < 20; slice++)
        {
            if (slice == 10)
            {
                loop.Send(new RemoveWire(++command, Rewired));
                loop.Send(new AddWire(++command, NewWire, "core.wire", null,
                    CircuitPoint.AtHole(Breadboard, "j17"), CircuitPoint.AtHole(Breadboard, "bp2")));
            }
            if (slice == 12)
                Press(1);
            if (slice == 13)
                Press(0);
            Step(LogicLoop.SliceNanoseconds);
        }
        return fingerprint.Value;
    }

    private static SimulationEngine Engine(LogicLoop loop) =>
        (SimulationEngine)typeof(LogicLoop).GetField("_engine", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(loop)!;

    /// <summary>FNV-1a over 64 bits. Voltages and readings are taken to a float's precision.</summary>
    private sealed class Fingerprint
    {
        public ulong Value { get; private set; } = 0xCBF29CE484222325UL;

        public void Add(SimulationEngine engine, Snapshot snapshot)
        {
            // Time, events, every net's value, short and analog voltage, every part's power and drives, burns and Heat.
            Mix(engine.StateFingerprint());
            var topology = snapshot.Topology;
            for (var net = 0; net < engine.NetCount; net++)
            {
                Mix((ulong)engine.TimeAtOne(net));
                Mix(Bits(engine.VoltageOfNet(net)));
            }
            foreach (var part in topology.Parts)
            {
                var id = part.Part.Id;
                for (var pin = 1; pin <= part.Data.Pins.Count; pin++)
                {
                    Mix((ulong)engine.Read(CircuitPoint.AtPin(id, pin)));
                    Mix((ulong)engine.ConflictNanoseconds(id, pin));
                }
                var size = part.Data.Reading?.Size ?? 0;
                foreach (var value in snapshot.Readings.Slice(part.ReadingOffset, size))
                    Mix(Bits(value));
                foreach (var value in snapshot.PartVisuals.Slice(part.VisualOffset, part.Data.VisualChannels.Count))
                    Mix(Bits(value));
            }
            foreach (var conflict in snapshot.PinConflicts)
                Mix(conflict ? 1UL : 0);
        }

        private static ulong Bits(double value) => (uint)BitConverter.SingleToInt32Bits((float)value);

        private void Mix(ulong value)
        {
            for (var i = 0; i < 8; i++)
            {
                Value ^= (byte)(value >> (8 * i));
                Value *= 0x100000001B3UL;
            }
        }
    }

    private sealed class Oscillator : IChip
    {
        private const int Clk = 3;
        private bool _high;

        public void OnPowerOn(IChipContext context)
        {
            _high = false;
            context.Schedule(500, 0);
        }

        public void OnInputsChanged(IChipContext context) => context.Drive(Clk, _high ? NetValue.Strong1 : NetValue.Strong0);

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            _high = !_high;
            context.Drive(Clk, _high ? NetValue.Strong1 : NetValue.Strong0);
            context.Schedule(500, 0);
        }
    }

    private sealed class TickClock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance(long nanoseconds) => _ticks += nanoseconds / 100;
    }
}
