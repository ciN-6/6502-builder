using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using RetroComputer.Testing.Shared;

BenchmarkSwitcher.FromTypes([typeof(CpuLoopBenchmark), typeof(ReferenceBuildBenchmark), typeof(WaitingOnLcdBenchmark)]).Run(args);

/// <summary>
/// The W65C02S on the part test bench running Klaus Dormann's functional image as memory. One operation is one clock cycle (the method runs
/// <see cref="CyclesPerOperation"/> of them per invocation), so the simulated cycles per real second are
/// <c>1 / mean time</c>. Run in Release: Debug turns the JIT optimisations off.
/// </summary>
public class CpuLoopBenchmark
{
    private const int CyclesPerOperation = 100_000;

    private CpuMemoryRig _rig = null!;

    [GlobalSetup]
    public void Setup()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "RetroComputer.slnx")))
            root = root.Parent;
        if (root is null)
            throw new DirectoryNotFoundException("RetroComputer.slnx not found above " + AppContext.BaseDirectory);

        var path = Path.Combine(root.FullName, "tests", "data", "klaus", "6502_functional_test.bin");
        if (!File.Exists(path))
            throw new FileNotFoundException($"The test data {path} is missing. Download it from the repository root with: sh tests/fetch-tests.sh");

        _rig = new CpuMemoryRig();
        _rig.Load(File.ReadAllBytes(path), start: 0x0400);
    }

    [Benchmark(OperationsPerInvoke = CyclesPerOperation)]
    public void Cycles()
    {
        for (var i = 0; i < CyclesPerOperation; i++)
            _rig.Cycle();
    }
}

/// <summary>
/// The PC's margin: a reference build on the real logic loop, engine and rules layer, validations included, its CPU
/// clocked at 1 MHz and run as fast as the PC allows (<see cref="ReferenceBuildRig"/>): <em>Assembly</em>'s, whose program
/// rotates the LEDs for good, and <em>RAM for the stack</em>'s, whose program has written its message and waits in
/// <c>jmp loop</c> once the rig is warm. One operation of <see cref="Cycles"/> is one clock cycle of the CPU, so the
/// simulated cycles per real second are <c>1 / mean time</c>; the margin before 1 MHz is that over a million. Run in
/// Release: Debug turns the JIT optimisations off.
/// </summary>
public class ReferenceBuildBenchmark
{
    /// <summary>Slices per invocation: 25 of 4 ms, 100 ms of simulated time.</summary>
    private const int Slices = 25;

    private ReferenceBuildRig _rig = null!;

    [Params(ReferenceBuildRig.Assembly, ReferenceBuildRig.RamForStack)]
    public string Build { get; set; } = null!;

    /// <summary>Whether an oscilloscope listens on two probes.</summary>
    [Params(false, true)]
    public bool Probed { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _rig = new ReferenceBuildRig(Build, Probed);
        if (!_rig.RanItsProgram)
            throw new InvalidOperationException($"The reference build {Build} did not succeed its validation while warming up: it is not running its program.");
    }

    [GlobalCleanup]
    public void Cleanup() => _rig.Dispose();

    /// <summary>Simulated cycles of the CPU, a slice at a time, no snapshot asked for.</summary>
    [Benchmark(OperationsPerInvoke = Slices * ReferenceBuildRig.CyclesPerSlice)]
    public void Cycles()
    {
        for (var slice = 0; slice < Slices; slice++)
            _rig.Slice();
    }

    /// <summary>One recompilation of the build while it runs, as an edit makes one.</summary>
    [Benchmark]
    public void Recompilation() => _rig.Recompile();
}

/// <summary>
/// The build the PC has to hold 1 MHz on with room to spare: <em>Waiting on the LCD</em>'s as it is, its crystal oscillator,
/// its LCD and its oscilloscope with both probes planted (<see cref="ReferenceBuildRig"/>). Its program has written its
/// message and waits in <c>jmp loop</c> once the rig is warm. One operation is one clock cycle, as in
/// <see cref="ReferenceBuildBenchmark"/>: 1.5 MHz is a mean under 667 ns. Run in Release.
/// </summary>
public class WaitingOnLcdBenchmark
{
    private const int Slices = 25;

    private ReferenceBuildRig _rig = null!;

    [GlobalSetup]
    public void Setup()
    {
        _rig = new ReferenceBuildRig(ReferenceBuildRig.WaitingOnLcd);
        if (!_rig.RanItsProgram)
            throw new InvalidOperationException("The reference build of Waiting on the LCD is not running its program.");
    }

    [GlobalCleanup]
    public void Cleanup() => _rig.Dispose();

    [Benchmark(OperationsPerInvoke = Slices * ReferenceBuildRig.CyclesPerSlice)]
    public void Cycles()
    {
        for (var slice = 0; slice < Slices; slice++)
            _rig.Slice();
    }
}
