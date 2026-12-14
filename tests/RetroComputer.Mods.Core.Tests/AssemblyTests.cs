using System.Reflection;

namespace RetroComputer.Mods.Core.Tests;

public sealed class AssemblyTests
{
    [Fact]
    public void The_core_mod_assembly_loads()
    {
        var assembly = Assembly.Load("RetroComputer.Mods.Core");

        Assert.Equal("RetroComputer.Mods.Core", assembly.GetName().Name);
    }
}
