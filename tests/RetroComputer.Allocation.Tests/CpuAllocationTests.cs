using RetroComputer.Testing.Shared;

namespace RetroComputer.Allocation.Tests;

public sealed class CpuAllocationTests
{
    private const int WarmUpCycles = 100_000;
    private const int MeasuredCycles = 200_000;

    /// <summary>
    /// The W65C02S on the part test bench runs the Klaus Dormann functional image, read as memory, with the
    /// allocation counter unchanged: no allocation site in the CPU loop (the guard does not rely on the JIT
    /// stack-allocating anything). Both reads are on the same thread with no await between them.
    /// </summary>
    [Fact]
    public void The_cpu_loop_on_the_bench_does_not_allocate()
    {
        var image = File.ReadAllBytes(CpuTestData.File(Path.Combine("klaus", "6502_functional_test.bin")));
        var rig = new CpuMemoryRig();
        rig.Load(image, start: 0x0400);
        for (var i = 0; i < WarmUpCycles; i++)
            rig.Cycle();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < MeasuredCycles; i++)
            rig.Cycle();
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        // The CPU did run the image rather than sit in reset.
        Assert.InRange(rig.Cpu.Registers.PC, 0x0400, 0xFFF9);
    }
}

/// <summary>The CPU reference images in <c>tests/data/</c>; a missing one fails with the fetch command, never skips.</summary>
internal static class CpuTestData
{
    public static string File(string relativePath)
    {
        var root = AppContext.BaseDirectory;
        for (var folder = new DirectoryInfo(root); folder is not null; folder = folder.Parent)
        {
            if (System.IO.File.Exists(Path.Combine(folder.FullName, "RetroComputer.slnx")))
            {
                var path = Path.Combine(folder.FullName, "tests", "data", relativePath);
                if (!System.IO.File.Exists(path))
                    Assert.Fail($"The test data {path} is missing. Download it from the repository root with: sh tests/fetch-tests.sh");
                return path;
            }
        }

        throw new DirectoryNotFoundException($"RetroComputer.slnx not found above {root}.");
    }
}
