using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// A fake client drives the real logic thread through the three channels only: commands, snapshots,
/// events (Docs/architecture.md, "Threads, loops and the three channels").
/// </summary>
public sealed class ThreeChannelTests
{
    private const int Board = 1, High = 2, First = 3, Second = 4;

    [Fact]
    public void A_client_places_parts_draws_wires_powers_on_and_reads_the_levels()
    {
        using var client = new FakeClient(TestParts.Registry(), TestParts.Career());

        // A high source wired to strip a; an inverter from strip a to strip b; a second from b to h0.
        client.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        client.Send(id => new PlacePart(id, High, TestParts.High.Id, null, new WorkbenchPoint(-500, 0)));
        client.Send(id => new AddWire(id, 10, TestParts.Wire.Id, null, CircuitPoint.AtPin(High, 1), CircuitPoint.AtHole(Board, "a1")));
        client.Send(id => new PlacePart(id, First, TestParts.Inverter.Id, null, default, [new(1, Board, "a2"), new(2, Board, "b2")]));
        client.Send(id => new PlacePart(id, Second, TestParts.Inverter.Id, null, default, [new(1, Board, "b3"), new(2, Board, "h0")]));
        var built = client.WaitForAllCommands();
        Assert.False(built.IsPowered);
        Assert.Equal(4, built.Topology.Parts.Length);
        Assert.Single(built.Topology.Wires);
        Assert.Equal(9, built.Career.Inventory[TestParts.Wire.Id]);

        client.Send(id => new SetPower(id, On: true));
        var running = client.WaitForAllCommands(snapshot => snapshot.SimulatedTime > 0);

        Assert.True(running.IsPowered);
        Assert.Equal(NetValue.Strong1, FakeClient.ValueAtPin(running, First, 1));
        Assert.Equal(NetValue.Strong0, FakeClient.ValueAtPin(running, First, 2));
        Assert.Equal(NetValue.Strong1, FakeClient.ValueAtPin(running, Second, 2));
        Assert.Same(built.Topology, running.Topology);
        var poweredOn = Assert.IsType<PoweredOn>(Assert.Single(client.Events));
        Assert.Equal(poweredOn.Seed, running.Seed);
    }

    [Fact]
    public void A_refused_command_comes_back_as_a_rejected_event_and_changes_nothing()
    {
        using var client = new FakeClient(TestParts.Registry(), TestParts.Career());
        client.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        client.Send(id => new PlacePart(id, First, TestParts.Inverter.Id, null, default, [new(1, Board, "a2"), new(2, Board, "b2")]));
        var before = client.WaitForAllCommands();

        var absent = client.Send(id => new PlacePart(id, 20, TestParts.Board.Id, null, default));
        var occupied = client.Send(id => new PlacePart(id, 21, TestParts.Inverter.Id, null, default, [new(1, Board, "a2"), new(2, Board, "b3")]));
        var taken = client.Send(id => new PlacePart(id, First, TestParts.High.Id, null, default));
        var after = client.WaitForAllCommands();

        Assert.Equal(
            [(absent, RejectionKeys.NotInInventory), (occupied, RejectionKeys.HoleOccupied), (taken, RejectionKeys.IdTaken)],
            client.Events.Cast<Rejected>().Select(rejected => (rejected.CommandId, rejected.MessageKey)));
        Assert.Same(before.Topology, after.Topology);
        Assert.Same(before.Career, after.Career);
    }

    [Fact]
    public void Two_power_ons_take_two_seeds_and_a_replay_takes_the_last_again()
    {
        using var client = new FakeClient(TestParts.Registry(), TestParts.Career());
        foreach (var replay in (bool[])[false, false, true])
        {
            client.Send(id => new SetPower(id, On: true, ReplaySameSeed: replay));
            client.WaitForAllCommands(snapshot => snapshot.IsPowered);
            client.Send(id => new SetPower(id, On: false));
            client.WaitForAllCommands(snapshot => !snapshot.IsPowered);
        }

        var seeds = client.Events.Cast<PoweredOn>().Select(on => on.Seed).ToList();

        Assert.Equal(3, seeds.Count);
        Assert.NotEqual(seeds[0], seeds[1]);
        Assert.Equal(seeds[1], seeds[2]);
    }

    /// <summary>
    /// While the client sends wires as fast as it can, another thread reads snapshots as fast as it can.
    /// Wire <c>n</c> is drawn by command <c>n</c>, so every snapshot must hold exactly the wires up to its
    /// <see cref="Snapshot.LastCommandId"/>, the inventory they left and nets for its own topology: a
    /// snapshot mixing two slices would break one of these.
    /// </summary>
    [Fact]
    public void A_snapshot_is_never_torn_and_says_how_far_commands_were_applied()
    {
        const int wires = TestParts.BoardHoles / 2;
        var career = TestParts.Career(wires);
        using var client = new FakeClient(TestParts.Registry(), career);
        client.Send(id => new PlacePart(id, Board, TestParts.Board.Id, null, default));
        client.Send(id => new SetPower(id, On: true));
        client.WaitForAllCommands(snapshot => snapshot.IsPowered);

        var failures = new List<string>();
        var applied = new HashSet<long>();
        var done = false;
        var reader = new Thread(() =>
        {
            var lastSequence = 0L;
            while (!Volatile.Read(ref done))
            {
                client.RequestSnapshot();
                if (!client.TryTakeSnapshot(out var snapshot)) continue;
                applied.Add(snapshot!.LastCommandId);
                var problem = Check(snapshot!, wires, lastSequence);
                if (problem is not null) failures.Add(problem);
                lastSequence = snapshot!.Sequence;
            }
        });
        reader.Start();

        // Commands 1 and 2 placed the board and powered on; wire n is command n, from h(2n) to h(2n+1).
        for (var wire = 3; wire < wires + 3; wire++)
        {
            var n = wire;
            client.Send(id => new AddWire(id, n, TestParts.Wire.Id, null,
                CircuitPoint.AtHole(Board, $"h{2 * (n - 3)}"), CircuitPoint.AtHole(Board, $"h{2 * (n - 3) + 1}")));
            if (wire % 10 == 0) Thread.Sleep(1);
        }
        var last = client.WaitForAllCommands();
        Volatile.Write(ref done, true);
        reader.Join();

        Assert.Empty(failures);
        Assert.True(applied.Count > 5, $"Snapshots saw {applied.Count} different last commands.");
        Assert.Equal(wires, last.Topology.Wires.Length);
        Assert.False(last.Career.Inventory.ContainsKey(TestParts.Wire.Id));
        Assert.Empty(client.Events.OfType<Rejected>());
    }

    private static string? Check(Snapshot snapshot, int wires, long lastSequence)
    {
        var applied = (int)Math.Max(0, snapshot.LastCommandId - 2);
        var topology = snapshot.Topology;
        if (snapshot.Sequence <= lastSequence)
            return $"Snapshot {snapshot.Sequence} after {lastSequence}.";
        if (topology.Wires.Length != applied)
            return $"Last command {snapshot.LastCommandId}, {topology.Wires.Length} wires.";
        if (applied > 0 && topology.Wires[^1].Wire.Id != snapshot.LastCommandId)
            return $"Last command {snapshot.LastCommandId}, last wire {topology.Wires[^1].Wire.Id}.";
        if (snapshot.Career.Inventory.GetValueOrDefault(TestParts.Wire.Id) != wires - applied)
            return $"Last command {snapshot.LastCommandId}, {snapshot.Career.Inventory.GetValueOrDefault(TestParts.Wire.Id)} wires in the inventory.";
        if (snapshot.NetValues.Length != topology.NetCount || snapshot.NetFractionsAtOne.Length != topology.NetCount)
            return $"{snapshot.NetValues.Length} net values for {topology.NetCount} nets.";
        return null;
    }
}
