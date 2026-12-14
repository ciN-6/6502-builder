using System.Reflection;

namespace RetroComputer.Simulation.Tests;

public sealed class AssemblyTests
{
    [Fact]
    public void The_simulation_assembly_loads()
    {
        var assembly = Assembly.Load("RetroComputer.Simulation");

        Assert.Equal("RetroComputer.Simulation", assembly.GetName().Name);
    }
}
