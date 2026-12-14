using System.Reflection;

namespace RetroComputer.Presentation.Tests;

public sealed class AssemblyTests
{
    [Fact]
    public void The_presentation_assembly_loads()
    {
        var assembly = Assembly.Load("RetroComputer.Presentation");

        Assert.Equal("RetroComputer.Presentation", assembly.GetName().Name);
    }
}
