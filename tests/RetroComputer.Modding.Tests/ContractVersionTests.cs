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

    [Fact]
    public void A_mod_built_against_this_version_or_an_older_minor_one_is_accepted()
    {
        var current = ContractVersion.Current;

        Assert.True(ContractVersion.Accepts(current));
        Assert.True(ContractVersion.Accepts(new Version(current.Major, current.Minor, current.Build + 1)));
        Assert.True(ContractVersion.Accepts(new Version(current.Major, 0, 0)));
    }

    [Fact]
    public void A_mod_built_against_another_major_version_or_a_newer_minor_one_is_refused()
    {
        var current = ContractVersion.Current;

        Assert.False(ContractVersion.Accepts(new Version(current.Major + 1, 0, 0)));
        Assert.False(ContractVersion.Accepts(new Version(current.Major + 1, current.Minor, current.Build)));
        Assert.False(ContractVersion.Accepts(new Version(current.Major, current.Minor + 1, 0)));
    }
}
