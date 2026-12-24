using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Game.Validations;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Simulation;

namespace RetroComputer.Allocation.Tests;

public sealed class LogicLoopAllocationTests
{
    private static readonly PartData SupplyData = new(
        "test.supply", "test.part.supply",
        [new(1, "+5V", PinKind.PushPull), new(2, "GND", PinKind.PushPull)],
        new ModulePackage(2), new Money(1));

    private static readonly PartData ClockData = new(
        "test.clock", "test.part.clock", [new(1, "OUT", PinKind.PushPull)], new ModulePackage(1), new Money(1));

    private static readonly PartData InverterData = new(
        "test.inverter", "test.part.inverter",
        [new(1, "A", PinKind.Input), new(2, "GND", PinKind.Ground), new(3, "Y", PinKind.PushPull), new(4, "VCC", PinKind.Power)],
        new DipPackage(4, DipWidth.Narrow), new Money(1));

    private static readonly PartData WireData = new(
        "test.wire", "test.part.wire", [], new BoardPackage(), new Money(1));

    /// <summary>A cable of two conductors: it joins the supply to the board's bottom rails.</summary>
    private static readonly PartData CableData = new(
        "test.cable", "test.part.cable", [], new WirePackage(2), new Money(1));

    /// <summary>A threshold no trial reaches: the judges of a tech asking it stay on the build.</summary>
    private const double Unreachable = 1e18;

    /// <summary>
    /// The logic loop, switched on and sent no command, allocates nothing: on a breadboard, a clock
    /// through an inverter powered from the rails, watched by an Arduino Mega
    /// whose reading each snapshot carries and the judges of three validations read, the trial of one growing all along
    /// and those of another completing again and again without reaching its success condition, runs for many slices,
    /// each publishing the snapshot asked for, which is taken, with the allocation counter unchanged. Its career is saved
    /// to a data folder, and waiting for the next save allocates nothing either.
    /// </summary>
    [Fact]
    public void The_logic_loop_powered_on_without_commands_does_not_allocate()
    {
        var (loop, clock, data, arduino, _, _) = PoweredLoop(
            new SuccessCondition(NopValidation.ValidationId, "work-units-per-second", Unreachable),
            new SuccessCondition(CycleCount.ValidationId, "work-units-per-second", Unreachable),
            new SuccessCondition(QuickCount.ValidationId, "work-units-per-second", Unreachable));
        for (var slice = 0; slice < 10; slice++)
            Slice(loop, clock);
        while (loop.TryTakeEvent(out _)) { }

        var before = GC.GetAllocatedBytesForCurrentThread();
        Snapshot? last = null;
        for (var slice = 0; slice < 100; slice++)
            last = Slice(loop, clock);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.NotNull(last);
        Assert.True(last.IsPowered);
        Assert.Equal(110 * LogicLoop.SliceNanoseconds - LogicLoop.SliceNanoseconds, last.SimulatedTime);
        Assert.True(last.EventCount > 100_000, $"{last.EventCount} events");
        Assert.False(loop.TryTakeEvent(out var unexpected), $"Unexpected event: {unexpected}.");
        Assert.Equal(0, after - before);
        Assert.True(last.Readings[last.Topology.Parts.Single(part => part.Part.Id == arduino).ReadingOffset] > 0);
        Assert.False(Directory.Exists(data.Path));
        Assert.Equal(NopValidation.Length, last.TrialOf(NopValidation.ValidationId).Length);
        Assert.Equal(int.MaxValue, last.TrialOf(CycleCount.ValidationId).Length);
        Assert.True(last.TrialOf(CycleCount.ValidationId).Progress > 1000);
        Assert.Equal(QuickCount.Length, last.TrialOf(QuickCount.ValidationId).Length);
    }

    /// <summary>
    /// The loop with a powered breadboard allocates nothing: a clock through an inverter powered from the board's own rails,
    /// no supply part, the rails held at 5 V and ground as the engine runs, in the same slices as the standard board's.
    /// </summary>
    [Fact]
    public void The_logic_loop_on_a_powered_breadboard_with_held_rails_does_not_allocate()
    {
        var registry = new PartRegistry();
        registry.Register(Breadboard.Data);
        registry.Register(WireData);
        registry.Register(ClockData, () => new Clock());
        registry.Register(InverterData, () => new Inverter());
        var career = new Career();
        career.Inventory.Add(Breadboard.Data.Id, Breadboard.PoweredGradeId);
        career.Inventory.Add(ClockData.Id);
        career.Inventory.Add(InverterData.Id);
        career.Inventory.Add(WireData.Id, 10);
        var clock = new SliceClock();
        var loop = new LogicLoop(registry, career, clock, () => 5, null,
            data: new DataFolder(Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"))));
        const int board = 1, source = 2, inverter = 3;
        var id = 0L;
        loop.Send(new PlacePart(++id, board, Breadboard.Data.Id, Breadboard.PoweredGradeId, default));
        loop.Send(new PlacePart(++id, source, ClockData.Id, null, default));
        // Pins 1 and 2 on row g, pins 3 and 4 back on row f: the DIP straddles the powered board's groove.
        loop.Send(new PlacePart(++id, inverter, InverterData.Id, null, default,
            [new(1, board, "g40"), new(2, board, "g41"), new(3, board, "f41"), new(4, board, "f40")]));
        loop.Send(Wire(++id, 12, CircuitPoint.AtHole(board, "bp40"), CircuitPoint.AtHole(board, "a40")));
        loop.Send(Wire(++id, 13, CircuitPoint.AtHole(board, "bn41"), CircuitPoint.AtHole(board, "l41")));
        loop.Send(Wire(++id, 14, CircuitPoint.AtPin(source, 1), CircuitPoint.AtHole(board, "l40")));
        loop.Send(new SetPower(++id, On: true));
        for (var slice = 0; slice < 10; slice++)
            Slice(loop, clock);
        while (loop.TryTakeEvent(out _)) { }

        var before = GC.GetAllocatedBytesForCurrentThread();
        Snapshot? last = null;
        for (var slice = 0; slice < 100; slice++)
            last = Slice(loop, clock);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.NotNull(last);
        Assert.True(last.IsPowered);
        Assert.True(last.EventCount > 1000, $"{last.EventCount} events");
        Assert.False(loop.TryTakeEvent(out var unexpected), $"Unexpected event: {unexpected}.");
        Assert.Equal(0, after - before);
    }

    /// <summary>
    /// A judge whose last success condition was met leaves the build between two slices, and the loop then runs without
    /// allocating, the other validations' trials untouched. The condition itself was met while the loop ran, which only
    /// ever allocates then, not while trials complete without reaching it.
    /// </summary>
    [Fact]
    public void A_judge_that_left_the_build_once_its_success_condition_was_met_leaves_a_loop_that_does_not_allocate()
    {
        var (loop, clock, _, _, career, _) = PoweredLoop(
            new SuccessCondition(CycleCount.ValidationId, "work-units-per-second", Unreachable),
            new SuccessCondition(QuickCount.ValidationId, "work-units-per-second", 0));
        // The first complete trial of the quick validation meets its condition, and its judge goes.
        for (var slice = 0; slice < 10; slice++)
            Slice(loop, clock);
        var tech = Assert.Single(career.UnlockedTechs);
        while (loop.TryTakeEvent(out _)) { }

        var before = GC.GetAllocatedBytesForCurrentThread();
        Snapshot? last = null;
        for (var slice = 0; slice < 100; slice++)
            last = Slice(loop, clock);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.NotNull(last);
        Assert.Equal(0, after - before);
        Assert.Equal(0, last.TrialOf(QuickCount.ValidationId).Length);
        Assert.True(last.TrialOf(CycleCount.ValidationId).Progress > 1000);
        Assert.False(loop.TryTakeEvent(out var unexpected), $"Unexpected event: {unexpected}.");
        Assert.NotEmpty(career.RecordsOf(tech));
    }

    /// <summary>
    /// Two techs ask a validation with a parameter for two values: each has its own judge, and its own trial in the
    /// snapshot, which complete again and again and meet a condition, all without the loop allocating.
    /// </summary>
    [Fact]
    public void Two_techs_on_one_validation_with_two_values_do_not_allocate()
    {
        TechData Asking(string id, int length) => new(
            id, $"test.tech.{id}", [],
            successConditions: [new SuccessCondition(ParametricCount.ValidationId, "work-units-per-second", 0, ParametricCount.Values(length))]);
        TechData[] more = [Asking("test.length-300", 300), Asking("test.length-500", 500)];
        var (loop, clock, _, _, career, _) = PoweredLoop([new SuccessCondition(CycleCount.ValidationId, "work-units-per-second", Unreachable)], more);
        // Long enough for both conditions to be met before the count: the Arduino logs one cycle each 100 µs, 40 a slice,
        // and the longest trial takes 500.
        for (var slice = 0; slice < 20; slice++)
            Slice(loop, clock);
        while (loop.TryTakeEvent(out _)) { }

        var before = GC.GetAllocatedBytesForCurrentThread();
        Snapshot? last = null;
        for (var slice = 0; slice < 100; slice++)
            last = Slice(loop, clock);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.NotNull(last);
        Assert.Equal(0, after - before);
        Assert.True(last.TrialOf(CycleCount.ValidationId).Progress > 1000);
        // Both conditions were met, in their own tech, and their judges left.
        Assert.All(more, tech => Assert.NotEmpty(career.RecordsOf(tech.Id)));
        Assert.Equal(2, career.RecordsOf(more[0].Id).Count + career.RecordsOf(more[1].Id).Count);
    }

    /// <summary>
    /// A complete trial that meets a success condition, the tech still short of another, allocates nothing in the logic
    /// loop: the career's room for it was made when the judges were refreshed. The allocations of a tech that succeeds,
    /// its announcement and what it unlocks, are one-shot messages and not counted here.
    /// </summary>
    [Fact]
    public void A_trial_that_meets_a_success_condition_does_not_allocate()
    {
        var (loop, clock, _, _, career, quick) = PoweredLoop(
            new SuccessCondition(CycleCount.ValidationId, "work-units-per-second", Unreachable),
            new SuccessCondition(QuickCount.ValidationId, "work-units-per-second", 0));
        for (var slice = 0; slice < 10; slice++)
            Slice(loop, clock);

        var tech = Assert.Single(career.UnlockedTechs);
        Assert.NotEmpty(career.RecordsOf(tech));
        Assert.NotEmpty(quick.CompletionAllocations);
        Assert.Equal(0, quick.CompletionAllocations[0]);
    }

    /// <summary>
    /// A loop switched on over a clock and an inverter watched by an Arduino Mega, its one tech, unlocked, asking
    /// <paramref name="conditions"/> of the validations <see cref="NopValidation"/>, <see cref="CycleCount"/> and
    /// <see cref="QuickCount"/>.
    /// </summary>
    private static (LogicLoop Loop, SliceClock Clock, DataFolder Data, int Arduino, Career Career, QuickCount Quick) PoweredLoop(params SuccessCondition[] conditions) =>
        PoweredLoop(conditions, []);

    private static (LogicLoop Loop, SliceClock Clock, DataFolder Data, int Arduino, Career Career, QuickCount Quick) PoweredLoop(
        SuccessCondition[] conditions, TechData[] moreTechs)
    {
        var registry = new PartRegistry();
        registry.Register(Breadboard.Data);
        registry.Register(WireData);
        registry.Register(CableData);
        registry.Register(SupplyData, () => new Supply());
        registry.Register(ClockData, () => new Clock());
        registry.Register(InverterData, () => new Inverter());
        registry.Register(ArduinoMega.Data, () => new ArduinoMega());
        var career = new Career();
        foreach (var part in (PartData[])[Breadboard.Data, SupplyData, ClockData, InverterData, ArduinoMega.Data])
            career.Inventory.Add(part.Id);
        career.Inventory.Add(WireData.Id, 10);
        career.Inventory.Add(CableData.Id);

        var clock = new SliceClock();
        // The folder is never written: the career changed, but the save interval does not pass.
        var data = new DataFolder(Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N")));
        var quick = new QuickCount();
        var techs = new TechTree(
            [new TechData("test.nop", "test.tech.nop", [], successConditions: conditions), .. moreTechs],
            registry, [new NopValidation(), new CycleCount(), quick, new ParametricCount()]);
        // The tech that asks for the validations is already unlocked: only then do their judges run.
        career.UnlockReadyTechs(techs);
        var loop = new LogicLoop(registry, career, clock, () => 5, techs, data: data);
        const int board = 1, supply = 2, source = 3, inverter = 4, arduino = 5;
        var id = 0L;
        loop.Send(new PlacePart(++id, board, Breadboard.Data.Id, null, default));
        loop.Send(new PlacePart(++id, supply, SupplyData.Id, null, default));
        loop.Send(new PlacePart(++id, source, ClockData.Id, null, default));
        loop.Send(new PlacePart(++id, inverter, InverterData.Id, null, default,
            [new(1, board, "f40"), new(2, board, "f41"), new(3, board, "e41"), new(4, board, "e40")]));
        // One cable of two conductors: the supply's +V and ground pins to the bottom rails, a column of two holes.
        loop.Send(new AddWire(
            ++id, 10, CableData.Id, null,
            new WireEnd([CircuitPoint.AtPin(supply, 1), CircuitPoint.AtPin(supply, 2)]),
            new WireEnd([CircuitPoint.AtHole(board, "bp1"), CircuitPoint.AtHole(board, "bn1")], Orientation.Quarter)));
        loop.Send(Wire(++id, 12, CircuitPoint.AtHole(board, "bp40"), CircuitPoint.AtHole(board, "a40")));
        loop.Send(Wire(++id, 13, CircuitPoint.AtHole(board, "bn41"), CircuitPoint.AtHole(board, "j41")));
        loop.Send(Wire(++id, 14, CircuitPoint.AtPin(source, 1), CircuitPoint.AtHole(board, "j40")));
        loop.Send(new PlacePart(++id, arduino, ArduinoMega.Data.Id, null, new WorkbenchPoint(0, -3000)));
        loop.Send(Wire(++id, 15, CircuitPoint.AtPin(source, 1), CircuitPoint.AtPin(arduino, ArduinoMega.Clock)));
        loop.Send(Wire(++id, 16, CircuitPoint.AtHole(board, "bn2"), CircuitPoint.AtPin(arduino, ArduinoMega.GroundPins[0])));
        loop.Send(Wire(++id, 17, CircuitPoint.AtHole(board, "f41"), CircuitPoint.AtPin(arduino, 53)));
        loop.Send(new SetPower(++id, On: true));
        return (loop, clock, data, arduino, career, quick);
    }

    /// <summary>One slice as the logic thread runs it, its snapshot asked for and taken. No xUnit assertion here: they allocate.</summary>
    private static Snapshot? Slice(LogicLoop loop, SliceClock clock)
    {
        clock.Advance();
        loop.RequestSnapshot();
        loop.RunSlice();
        return loop.TryTakeSnapshot(out var snapshot) ? snapshot : null;
    }

    private static AddWire Wire(long id, int wireId, CircuitPoint from, CircuitPoint to) =>
        new(id, wireId, WireData.Id, null, from, to);

    /// <summary>A real-time clock that moves on by one slice each time it is told.</summary>
    private sealed class SliceClock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance() => _ticks += LogicLoop.SliceNanoseconds / 100;
    }

    /// <summary>A work unit each time the Arduino's count of cycles moves, in a trial that never completes.</summary>
    private sealed class CycleCount : IValidation
    {
        public const string ValidationId = "test.cycle-count";

        public string Id => ValidationId;

        public string InterfacePart => ArduinoMega.Data.Id;

        public int TrialLength => int.MaxValue;

        public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

        public IJudge CreateJudge() => new Judge();

        internal sealed class Judge(int length = int.MaxValue, List<long>? completions = null) : IJudge
        {
            private double _seen;
            private int _units;

            public void Begin(IJudgeContext context)
            {
                _seen = context.Reading[0];
                context.StartTrial();
            }

            public void Observe(IJudgeContext context)
            {
                if (context.Reading[0] == _seen) return;
                _seen = context.Reading[0];
                if (completions is null)
                {
                    context.WorkUnit();
                    return;
                }
                // What the loop allocates while this work unit completes a trial, which no xUnit call may muddy: noted after.
                var before = GC.GetAllocatedBytesForCurrentThread();
                context.WorkUnit();
                var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                // Only the room made for them: a list that grows would allocate in the loop it measures.
                if (++_units % length == 0 && completions.Count < completions.Capacity)
                    completions.Add(allocated);
            }
        }
    }

    /// <summary>
    /// A work unit each time the Arduino's count of cycles moves, in trials of a few hundred work units: they complete again
    /// and again.
    /// </summary>
    private sealed class QuickCount : IValidation
    {
        public const string ValidationId = "test.quick-count";

        public const int Length = 200;

        public string Id => ValidationId;

        public string InterfacePart => ArduinoMega.Data.Id;

        public int TrialLength => Length;

        public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

        /// <summary>What the loop allocated during the work unit that completed each trial, in bytes, in order.</summary>
        public List<long> CompletionAllocations { get; } = new(64);

        public IJudge CreateJudge() => new CycleCount.Judge(Length, CompletionAllocations);
    }

    /// <summary>The same count as <see cref="QuickCount"/>, in trials as long as its <c>length</c> parameter says.</summary>
    private sealed class ParametricCount(int length = 0) : IValidation
    {
        public const string ValidationId = "test.parametric-count";

        public static ValidationValues Values(int length) =>
            new([new("length", length.ToString(System.Globalization.CultureInfo.InvariantCulture))]);

        public string Id => ValidationId;

        public string InterfacePart => ArduinoMega.Data.Id;

        public IReadOnlyList<string> Parameters { get; } = ["length"];

        public IValidation Configure(IReadOnlyDictionary<string, string> values) =>
            new ParametricCount(int.Parse(values["length"], System.Globalization.CultureInfo.InvariantCulture));

        public int TrialLength => length;

        public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

        public IJudge CreateJudge() => new CycleCount.Judge(length);
    }

    private sealed class Supply : IChip
    {
        public void OnInputsChanged(IChipContext context)
        {
            context.Drive(1, NetValue.Strong1);
            context.Drive(2, NetValue.Strong0);
        }

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }

    private sealed class Clock : IChip
    {
        private bool _high;

        public void OnPowerOn(IChipContext context) => context.Schedule(500, 0);

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            _high = !_high;
            context.Drive(1, _high ? NetValue.Strong1 : NetValue.Strong0);
            context.Schedule(500 + context.Random.NextInt32(3), 0);
        }
    }

    private sealed class Inverter : IChip
    {
        public void OnInputsChanged(IChipContext context)
        {
            var a = context.Read(1);
            context.Drive(3, a.IsHigh() ? NetValue.Strong0 : a.IsLow() ? NetValue.Strong1 : NetValue.X);
        }

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }
}
