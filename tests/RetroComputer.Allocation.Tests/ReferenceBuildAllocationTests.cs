using RetroComputer.Game;
using RetroComputer.Testing.Shared;

namespace RetroComputer.Allocation.Tests;

public sealed class ReferenceBuildAllocationTests
{
    private const int Slices = 100;

    private static readonly RecordId RotationRecord = new("core.rotation", "work-units-per-second");

    /// <summary>
    /// The reference build of <em>Assembly</em>, the benchmark's, run on the real logic loop at 1 MHz for 400,000 cycles,
    /// a snapshot taken each slice: nothing allocates. Its program rotates the LEDs, and the Rotation validation judged
    /// it while warming up: a trial of eighteen steps of nine cycles, at 1 MHz, which met <em>Assembly</em>'s success
    /// condition and kept its metrics as that tech's records; its judge then left the build.
    /// </summary>
    [Fact]
    public void The_reference_build_of_Assembly_run_for_400_000_cycles_does_not_allocate()
    {
        using var rig = new ReferenceBuildRig();
        // The three snapshots of the triple buffer grow to the build's size as each is first written.
        for (var slice = 0; slice < 10; slice++)
            rig.Slice(snapshot: true);
        while (rig.Loop.TryTakeEvent(out _)) { }

        var before = GC.GetAllocatedBytesForCurrentThread();
        Game.Logic.Snapshot? last = null;
        for (var slice = 0; slice < Slices; slice++)
            last = rig.Slice(snapshot: true);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        Assert.NotNull(last);
        Assert.True(last.IsPowered);
        Assert.False(rig.Loop.TryTakeEvent(out var unexpected), $"Unexpected event: {unexpected}.");
        Assert.Equal(400_000, Slices * ReferenceBuildRig.CyclesPerSlice);
        Assert.Equal(18 / 162e-6, rig.Career.RecordsOf("core.assembly")[RotationRecord], 6);
    }
}
