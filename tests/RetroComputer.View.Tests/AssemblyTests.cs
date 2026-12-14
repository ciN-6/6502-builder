using System.Reflection;

namespace RetroComputer.View.Tests;

public sealed class AssemblyTests
{
    [Fact]
    public void The_view_assembly_loads()
    {
        var assembly = Assembly.Load("RetroComputer.View");

        Assert.Equal("RetroComputer.View", assembly.GetName().Name);
    }
}
