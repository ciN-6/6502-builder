using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Testing.Shared;

/// <summary>
/// A reference build on the real logic loop, <em>Assembly</em>'s (CPU, ROM, 74HC00, VIA, LEDs, Arduino Mega),
/// <em>RAM for the stack</em>'s (the same with a RAM, a 74HC1G00 and the 8×2 LCD) or <em>Waiting on the LCD</em>'s (the same
/// with its own crystal oscillator, a capacitor and an oscilloscope, CH1 on the LCD's E and CH2 on PB7), its
/// engine and its rules layer, validations included, run as fast as the PC allows: the real clock the loop paces
/// itself against is moved by hand, one slice at a time, so the loop never waits and the simulation speed plays no
/// part. Shared, as a linked source file, by the zero-allocation guard and the benchmark.
/// </summary>
/// <remarks>
/// The clock module stops at 500 Hz, where one slice holds two clock cycles and the loop's own work would hide the
/// build's. In the builds that have one, the rig plants a 1 MHz oscillator in its place instead, with the same data, so the build loads unchanged:
/// a square wave on CLK, as M4's crystal oscillator will give. Every other part is the core mod's, loaded by the
/// real mod loader from <c>mods/</c> beside the program, and the career from <c>ReferenceBuilds/</c> beside it, in the
/// folder named after the build. A command the loop refuses makes the rig throw: what it would measure is not what it says.
/// </remarks>
internal sealed class ReferenceBuildRig : IDisposable
{
    /// <summary>The builds the rig can run, by the name of their reference career.</summary>
    public const string Assembly = "assembly", RamForStack = "ram-for-stack", WaitingOnLcd = "waiting-on-lcd", CleanClock = "clean-clock";

    /// <summary>The oscillator's frequency: 1 MHz, half a period of 500 ns.</summary>
    public const long HalfPeriodNanoseconds = 500;

    /// <summary>The CPU's clock cycles in one slice: 4,000.</summary>
    public const int CyclesPerSlice = (int)(LogicLoop.SliceNanoseconds / (2 * HalfPeriodNanoseconds));

    /// <summary>Simulated before the rig is handed over: 200 ms, the reset pressed from 4 to 8 ms, then the program running.</summary>
    private const int WarmUpSlices = 50;

    private const string ClockModule = "core.clock-module", Wire = "core.wire";
    private const int Button = 6;

    /// <summary>
    /// The wire of both reference builds from the breadboard's j17 to its bp2, that <see cref="Recompile"/> takes out and
    /// puts back, and the id it takes the first time it is put back: above every id of the builds.
    /// </summary>
    private const int RewiredId = 10, Breadboard = 1, FirstNewWireId = 1_000_000;

    private static readonly Lazy<LoadedMods> Mods = new(() => ModLoader.Load(Path.Combine(AppContext.BaseDirectory, "mods")));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-bench", Guid.NewGuid().ToString("N"));
    private readonly HandClock _clock = new();
    private readonly string _build;
    private long _commandId;
    private int _wireId = RewiredId, _nextWireId = FirstNewWireId;

    /// <summary>The oscilloscope <see cref="ReferenceBuildRig(string, bool)"/> plants its probes from, by its id in the build.</summary>
    public const int OscilloscopeId = 900_000;

    private const string Oscilloscope = "core.oscilloscope";

    /// <param name="build"><see cref="Assembly"/>, <see cref="RamForStack"/> or <see cref="WaitingOnLcd"/>.</param>
    /// <param name="probed">
    /// Whether an oscilloscope is added with both probes planted: CH1 on the clock with its ground beside it, CH2 on a line
    /// of the CPU with its ground far off on the rail. Not for <see cref="WaitingOnLcd"/>, which has its own, always.
    /// </param>
    public ReferenceBuildRig(string build = Assembly, bool probed = false)
    {
        _build = build;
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

        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", build);
        var data = new DataFolder(_folder);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(build, "main"))!);
        File.Copy(Path.Combine(source, "career.json"), data.CareerFile(build));
        File.Copy(Path.Combine(source, "workbenches", "main.json"), data.WorkbenchFile(build, "main"));
        Career = data.LoadCareer(build, registry);
        if (probed)
            Career.Inventory.Add(Oscilloscope, "100-mhz");
        Loop = new LogicLoop(registry, Career, _clock, () => 42, mods.Techs);

        if (probed)
        {
            Loop.Send(new PlacePart(++_commandId, OscilloscopeId, Oscilloscope, "100-mhz", new WorkbenchPoint(0, 6000), null));
            Loop.Send(new PlaceProbe(++_commandId, OscilloscopeId, 0, Hole("g42"), Hole("g40")));
            Loop.Send(new PlaceProbe(++_commandId, OscilloscopeId, 1, Hole("j18"), Hole("bn2")));
        }
        Loop.Send(new SetPower(++_commandId, On: true));
        Slice();
        Loop.Send(new SetControl(++_commandId, Button, "press", 1));
        Slice();
        Loop.Send(new SetControl(++_commandId, Button, "press", 0));
        for (var slice = 2; slice < WarmUpSlices; slice++)
            Slice();
        ThrowIfRefused();
    }

    public LogicLoop Loop { get; }

    public Career Career { get; }

    /// <summary>
    /// Whether the build's program ran as the rig warmed up: <em>Assembly</em>'s completed a Rotation trial, and <em>RAM
    /// for the stack</em>'s is in the <c>jmp</c> it ends on, past all its subroutines, which only come back from the RAM, and
    /// so is <em>Waiting on the LCD</em>'s, whose program ends at the same address.
    /// No validation can tell it of <em>RAM for the stack</em> at 1 MHz, where the Arduino misses most cycles: the rig reads the address of the
    /// last one it logged, after one more slice.
    /// </summary>
    public bool RanItsProgram => _build == Assembly
        ? Career.RecordsOf("core.assembly").ContainsKey(new RecordId("core.rotation", "work-units-per-second"))
        : LastAddressLogged() is >= ClosingJump and < ClosingJump + 3;

    /// <summary>Where <em>RAM for the stack</em>'s program and <em>Waiting on the LCD</em>'s end, on <c>loop: jmp loop</c>, three bytes.</summary>
    private const int ClosingJump = 0x8067;

    private int LastAddressLogged()
    {
        var snapshot = Slice(snapshot: true)!;
        var arduino = snapshot.Topology.Parts.Single(part => part.Part.PartId == "core.arduino-mega");
        var layout = arduino.Data.Reading!;
        var reading = snapshot.Readings.Slice(arduino.ReadingOffset, layout.Size);
        var count = (long)reading[layout.Offset("count")];
        var address = layout.Fields.Single(field => field.Id == "address");
        return count > 0 ? (int)reading[layout.Offset("address") + (int)((count - 1) % address.Length)] : -1;
    }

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
    /// The reset button is pressed for a slice and released, the release applied with no time passing: the program starts
    /// over as the next slices run.
    /// </summary>
    public void Reset()
    {
        Loop.Send(new SetControl(++_commandId, Button, "press", 1));
        Slice();
        Loop.Send(new SetControl(++_commandId, Button, "press", 0));
        Loop.RunSlice();
    }

    /// <summary>
    /// One recompilation while the build runs, as an edit makes one: the wire from j17 to bp2 is taken out and put back
    /// in the same batch of commands, which recompiles the build once and hands the circuit to the engine. No time passes.
    /// The wire comes back under a new id each time: the loop refuses an id it has seen. The events raised so far are
    /// taken.
    /// </summary>
    /// <exception cref="InvalidOperationException">The loop refused a command.</exception>
    public void Recompile()
    {
        Loop.Send(new RemoveWire(++_commandId, _wireId));
        _wireId = _nextWireId++;
        Loop.Send(new AddWire(++_commandId, _wireId, Wire, null, CircuitPoint.AtHole(Breadboard, "j17"), CircuitPoint.AtHole(Breadboard, "bp2")));
        Loop.RunSlice();
        ThrowIfRefused();
    }

    private static CircuitPoint Hole(string name) => CircuitPoint.AtHole(Breadboard, name);

    private void ThrowIfRefused()
    {
        while (Loop.TryTakeEvent(out var gameEvent))
        {
            if (gameEvent is Rejected rejected)
                throw new InvalidOperationException($"Command {rejected.CommandId} refused: {rejected.MessageKey}.");
        }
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
