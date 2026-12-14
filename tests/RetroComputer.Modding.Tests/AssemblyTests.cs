using System.Reflection;

namespace RetroComputer.Modding.Tests;

public sealed class AssemblyTests
{
    [Fact]
    public void The_contract_assembly_loads()
    {
        var assembly = Assembly.Load("RetroComputer.Modding");

        Assert.Equal("RetroComputer.Modding", assembly.GetName().Name);
    }
}
