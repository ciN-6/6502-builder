using RetroComputer.Game.Logic;
using RetroComputer.Mods.Core;
using RetroComputer.Testing.Shared;

namespace RetroComputer.Allocation.Tests;

/// <summary>The rig the benchmark measures on does what it says it does.</summary>
public sealed class ReferenceBuildRigTests
{
    [Theory]
    [InlineData(ReferenceBuildRig.Assembly)]
    [InlineData(ReferenceBuildRig.RamForStack)]
    [InlineData(ReferenceBuildRig.WaitingOnLcd)]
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
    [InlineData(ReferenceBuildRig.WaitingOnLcd)]
    public void The_build_runs_its_program_while_the_rig_warms_up(string build)
    {
        using var rig = new ReferenceBuildRig(build);

        Assert.True(rig.RanItsProgram);
    }

    /// <summary>Probes only listen: the build does the same with them as without, and the oscilloscope captures meanwhile.</summary>
    [Theory]
    [InlineData(ReferenceBuildRig.Assembly)]
    [InlineData(ReferenceBuildRig.RamForStack)]
    public void Probes_planted_one_of_them_with_a_far_ground_leave_the_build_doing_the_same(string build)
    {
        using var bare = new ReferenceBuildRig(build);
        using var probed = new ReferenceBuildRig(build, probed: true);
        // Asked of both: the answer may take the rig a slice further.
        Assert.True(bare.RanItsProgram);
        Assert.True(probed.RanItsProgram);

        for (var frame = 0; frame < 10; frame++)
        {
            var (without, with) = (bare.Slice(snapshot: true)!, probed.Slice(snapshot: true)!);

            foreach (var part in without.Topology.Parts)
            {
                var other = with.Topology.Parts.Single(each => each.Part.Id == part.Part.Id);
                Assert.Equal(
                    without.PartVisuals.Slice(part.VisualOffset, part.Data.VisualChannels.Count).ToArray(),
                    with.PartVisuals.Slice(other.VisualOffset, other.Data.VisualChannels.Count).ToArray());
                var size = part.Data.Reading?.Size ?? 0;
                Assert.Equal(without.Readings.Slice(part.ReadingOffset, size).ToArray(), with.Readings.Slice(other.ReadingOffset, size).ToArray());
            }
        }

        var last = probed.Slice(snapshot: true)!;
        var oscilloscope = last.Topology.Parts.Single(part => part.Part.Id == ReferenceBuildRig.OscilloscopeId);
        double Read(string field) => last.Readings[oscilloscope.ReadingOffset + Oscilloscope.Reading.Offset(field)];
        Assert.True(Read("capture") > 0);
        Assert.Equal(1_000_000, Read("ch1-frequency"), 1.0);
        Assert.Equal((1.0, 1.0), (Read("ch1-grounded"), Read("ch2-grounded")));
        Assert.True(Read("ch2-span") > 787, $"{Read("ch2-span")} mils");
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
