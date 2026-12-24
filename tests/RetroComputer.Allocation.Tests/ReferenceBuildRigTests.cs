using RetroComputer.Game.Logic;
using RetroComputer.Testing.Shared;

namespace RetroComputer.Allocation.Tests;

/// <summary>The rig the benchmark measures on does what it says it does.</summary>
public sealed class ReferenceBuildRigTests
{
    [Theory]
    [InlineData(ReferenceBuildRig.Assembly)]
    [InlineData(ReferenceBuildRig.RamForStack)]
    public void Each_call_to_Recompile_recompiles_the_build(string build)
    {
        using var rig = new ReferenceBuildRig(build);
        var version = Version(rig);

        for (var call = 1; call <= 4; call++)
        {
            rig.Recompile();

            Assert.Equal(version + call, Version(rig));
        }
    }

    [Theory]
    [InlineData(ReferenceBuildRig.Assembly)]
    [InlineData(ReferenceBuildRig.RamForStack)]
    public void The_build_runs_its_program_while_the_rig_warms_up(string build)
    {
        using var rig = new ReferenceBuildRig(build);

        Assert.True(rig.RanItsProgram);
    }

    [Fact]
    public void A_refused_command_makes_the_rig_fail()
    {
        using var rig = new ReferenceBuildRig();
        // A wire the build does not hold: the loop refuses to take it out.
        rig.Loop.Send(new RemoveWire(1_000, 999_999));

        var failure = Assert.Throws<InvalidOperationException>(rig.Recompile);

        Assert.Contains("core.rejected.", failure.Message, StringComparison.Ordinal);
    }

    private static long Version(ReferenceBuildRig rig) => rig.Slice(snapshot: true)!.Topology.Version;
}
