using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Testing.Shared;

/// <summary>
/// The reference build of <em>Assembly</em> (CPU, ROM, 74HC00, VIA, LEDs, Arduino Mega) on the real logic loop, its
/// engine and its rules layer, validations included, run as fast as the PC allows: the real clock the loop paces
/// itself against is moved by hand, one slice at a time, so the loop never waits and the simulation speed plays no
/// part. Shared, as a linked source file, by the zero-allocation guard and the benchmark.
/// </summary>
/// <remarks>
/// The clock module stops at 500 Hz, where one slice holds two clock cycles and the loop's own work would hide the
/// build's. The rig plants a 1 MHz oscillator in its place instead, with the same data, so the build loads unchanged:
/// a square wave on CLK, as M4's crystal oscillator will give. Every other part is the core mod's, loaded by the
/// real mod loader from <c>mods/</c> beside the program, and the career from <c>ReferenceBuilds/assembly</c> beside it.
/// </remarks>
internal sealed class ReferenceBuildRig : IDisposable
{
    /// <summary>The oscillator's frequency: 1 MHz, half a period of 500 ns.</summary>
    public const long HalfPeriodNanoseconds = 500;

    /// <summary>The CPU's clock cycles in one slice: 4,000.</summary>
    public const int CyclesPerSlice = (int)(LogicLoop.SliceNanoseconds / (2 * HalfPeriodNanoseconds));

    /// <summary>Simulated before the rig is handed over: 200 ms, the reset pressed from 4 to 8 ms, then the program rotating.</summary>
    private const int WarmUpSlices = 50;

    private const string CareerId = "assembly", ClockModule = "core.clock-module", Wire = "core.wire";
    private const int Button = 6;

    /// <summary>A wire of the reference build, from the breadboard's j17 to its bp2, that <see cref="Recompile"/> takes out and puts back.</summary>
    private const int RewiredId = 10, Breadboard = 1;

    private static readonly Lazy<LoadedMods> Mods = new(() => ModLoader.Load(Path.Combine(AppContext.BaseDirectory, "mods")));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-bench", Guid.NewGuid().ToString("N"));
    private readonly HandClock _clock = new();
    private long _commandId;

    public ReferenceBuildRig()
    {
        var mods = Mods.Value;
        var registry = new PartRegistry();
        foreach (var part in mods.Parts.Parts)
        {
            var registered = part;
            if (part.Data.Id == ClockModule)
                registry.Register(part.Data, () => new Oscillator());
            else
                registry.Register(part.Data, part.CreateChip() is null ? null : () => registered.CreateChip()!);
        }

        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", CareerId);
        var data = new DataFolder(_folder);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        File.Copy(Path.Combine(source, "career.json"), data.CareerFile(CareerId));
        File.Copy(Path.Combine(source, "workbenches", "main.json"), data.WorkbenchFile(CareerId, "main"));
        Career = data.LoadCareer(CareerId, registry);
        Loop = new LogicLoop(registry, Career, _clock, () => 42, mods.Techs);

        Loop.Send(new SetPower(++_commandId, On: true));
        Slice();
        Loop.Send(new SetControl(++_commandId, Button, "press", 1));
        Slice();
        Loop.Send(new SetControl(++_commandId, Button, "press", 0));
        for (var slice = 2; slice < WarmUpSlices; slice++)
            Slice();
    }

    public LogicLoop Loop { get; }

    public Career Career { get; }

    /// <summary>
    /// One slice as the logic thread runs it: 4 ms of simulated time, <see cref="CyclesPerSlice"/> cycles of the CPU, a
    /// snapshot asked for and taken when told, as the view asks for one each frame.
    /// </summary>
    public Snapshot? Slice(bool snapshot = false)
    {
        _clock.Advance(TimeSpan.FromTicks(LogicLoop.SliceNanoseconds / 100));
        if (snapshot) Loop.RequestSnapshot();
        Loop.RunSlice();
        return snapshot && Loop.TryTakeSnapshot(out var taken) ? taken : null;
    }

    /// <summary>
    /// One recompilation while the build runs, as an edit makes one: the wire from j17 to bp2 is taken out and put back
    /// in the same batch of commands, which recompiles the build once and hands the circuit to the engine. No time passes.
    /// </summary>
    public void Recompile()
    {
        Loop.Send(new RemoveWire(++_commandId, RewiredId));
        Loop.Send(new AddWire(++_commandId, RewiredId, Wire, null, CircuitPoint.AtHole(Breadboard, "j17"), CircuitPoint.AtHole(Breadboard, "bp2")));
        Loop.RunSlice();
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    /// <summary>A square wave on CLK at 1 MHz from power-on, in the clock module's place; its controls do nothing.</summary>
    private sealed class Oscillator : IChip
    {
        private const int Clk = 3;
        private bool _high;

        public void OnPowerOn(IChipContext context)
        {
            _high = false;
            context.Schedule(HalfPeriodNanoseconds, 0);
        }

        public void OnInputsChanged(IChipContext context) => context.Drive(Clk, _high ? NetValue.Strong1 : NetValue.Strong0);

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            _high = !_high;
            context.Drive(Clk, _high ? NetValue.Strong1 : NetValue.Strong0);
            context.Schedule(HalfPeriodNanoseconds, 0);
        }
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
