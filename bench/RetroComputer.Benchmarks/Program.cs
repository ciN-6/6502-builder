using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using RetroComputer.Testing.Shared;

BenchmarkRunner.Run<CpuLoopBenchmark>(args: args);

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
