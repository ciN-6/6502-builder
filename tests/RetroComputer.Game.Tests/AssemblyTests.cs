using System.Reflection;

namespace RetroComputer.Game.Tests;

public sealed class AssemblyTests
{
    [Fact]
    public void The_rules_layer_assembly_loads()
    {
        var assembly = Assembly.Load("RetroComputer.Game");

        Assert.Equal("RetroComputer.Game", assembly.GetName().Name);
    }
}
