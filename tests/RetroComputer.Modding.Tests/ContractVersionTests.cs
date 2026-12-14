using System.Reflection;

namespace RetroComputer.Modding.Tests;

public sealed class ContractVersionTests
{
    [Fact]
    public void The_contract_version_is_semver()
    {
        var version = ContractVersion.Current;

        Assert.Equal(-1, version.Revision);
        Assert.True(version.Build >= 0);
    }

    [Fact]
    public void The_contract_version_is_the_assembly_version()
    {
        var assembly = typeof(ContractVersion).Assembly.GetName().Version!;

        Assert.Equal(new Version(assembly.Major, assembly.Minor, assembly.Build), ContractVersion.Current);
    }

    [Fact]
    public void The_assembly_carries_the_version_in_semver_form()
    {
        var informational = typeof(ContractVersion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

        Assert.StartsWith(ContractVersion.Current.ToString(3), informational, StringComparison.Ordinal);
    }
}
