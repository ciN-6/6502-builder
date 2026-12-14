using System.Reflection;

namespace RetroComputer.Modding.Testing.Tests;

public sealed class AssemblyTests
{
    [Fact]
    public void The_part_test_bench_assembly_loads()
    {
        var assembly = Assembly.Load("RetroComputer.Modding.Testing");

        Assert.Equal("RetroComputer.Modding.Testing", assembly.GetName().Name);
    }
}
