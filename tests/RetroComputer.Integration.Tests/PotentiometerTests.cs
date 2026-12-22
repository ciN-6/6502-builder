using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Simulation;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The 10 kΩ potentiometer between the rails of a breadboard, played through the three channels on the real logic
/// thread, with the core mod: its wiper's level follows the knob, and the knob is a control of the build.
/// </summary>
public sealed class PotentiometerTests : IDisposable
{
    private const int Board = 1, Power = 2, Pot = 3;
    private const string PotId = "core.potentiometer-10k";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    /// <summary>A career with a potentiometer in its inventory: no tech sells it yet.</summary>
    private static Career CareerWithAPot()
    {
        var career = new Career();
        career.Inventory.Add(PotId);
        return career;
    }

    /// <summary>
    /// The breadboard and the power module (+5 V on the bottom positive rail, ground on the negative); the pot planted by its
    /// pins in h20, g21 and h22, its pin 1 wired to ground and its pin 3 to +5 V from column 20 and 22.
    /// </summary>
    private static void Build(FakeClient client)
    {
        HardWiredNopTests.Buy(client, "core.breadboard");
        HardWiredNopTests.Buy(client, "core.power-module");
        HardWiredNopTests.Buy(client, "core.wire", 4);
        client.Send(id => new PlacePart(id, Board, "core.breadboard", null, default));
        client.Send(id => new PlacePart(id, Power, "core.power-module", null, new WorkbenchPoint(-300, 0)));
        client.Send(id => new PlacePart(id, Pot, PotId, null, new WorkbenchPoint(1900, 1200), [new(1, Board, "h20"), new(2, Board, "g21"), new(3, Board, "h22")]));
        client.Send(id => new AddWire(id, 90, "core.wire", null, CircuitPoint.AtPin(Power, 1), CircuitPoint.AtHole(Board, "bp1")));
        client.Send(id => new AddWire(id, 91, "core.wire", null, CircuitPoint.AtPin(Power, 2), CircuitPoint.AtHole(Board, "bn1")));
        client.Send(id => new AddWire(id, 92, "core.wire", null, CircuitPoint.AtHole(Board, "j20"), CircuitPoint.AtHole(Board, "bn2")));
        client.Send(id => new AddWire(id, 93, "core.wire", null, CircuitPoint.AtHole(Board, "j22"), CircuitPoint.AtHole(Board, "bp2")));
    }

    private static NetValue Wiper(Snapshot snapshot) => FakeClient.ValueAtPin(snapshot, Pot, 2);

    [Fact]
    public void The_pot_is_not_on_sale_until_the_tech_that_sells_it_exists()
    {
        var shop = new Shop(CoreMod.Loaded.Parts, CoreMod.Loaded.Techs);
        var everyTech = CoreMod.Loaded.Techs.Techs.Select(tech => tech.Id).ToList();

        Assert.True(CoreMod.Loaded.Parts.TryGet(PotId, out _));
        Assert.DoesNotContain(shop.Offers(everyTech), offer => offer.PartId == PotId);
        Assert.DoesNotContain(CoreMod.Loaded.Techs.Techs.SelectMany(tech => tech.UnlockedParts), part => part.PartId == PotId);
    }

    [Fact]
    public void Between_the_rails_the_wiper_s_level_follows_the_angle_with_no_recompilation_and_the_trial_runs_on()
    {
        using var client = new FakeClient(CoreMod.Loaded, CareerWithAPot());
        client.WaitFor(_ => true);
        Build(client);
        client.Send(id => new SetPower(id, On: true));
        var halfway = client.WaitForAllCommands(snapshot => snapshot.SimulatedTime > 0);
        Assert.Empty(client.Events.OfType<Rejected>());
        Assert.Equal([140], halfway.Topology.Parts.Single(part => part.Part.Id == Pot).ControlValues);
        Assert.Equal(NetValue.X, Wiper(halfway));

        foreach (var (angle, level) in new[] { (0, NetValue.Weak0), (60, NetValue.Weak0), (140, NetValue.X), (220, NetValue.Weak1), (280, NetValue.Weak1) })
        {
            client.Send(id => new SetControl(id, Pot, "angle", angle));
            var turned = client.WaitForAllCommands(snapshot => snapshot.Topology.Parts.Single(part => part.Part.Id == Pot).ControlValues[0] == angle);

            Assert.Equal(level, Wiper(turned));
            Assert.Equal(halfway.TrialsBrokenAt, turned.TrialsBrokenAt);
        }

        Assert.Empty(client.Events.OfType<Rejected>());
        Assert.Empty(client.Events.OfType<PartExceptionThrown>());
    }

    [Fact]
    public void The_angle_comes_back_with_the_saved_career_and_undoing_another_change_leaves_it_alone()
    {
        var data = new DataFolder(_folder);
        using (var client = new FakeClient(CoreMod.Loaded, CareerWithAPot(), data))
        {
            Build(client);
            client.Send(id => new SetControl(id, Pot, "angle", 201));
            // Another change, then its undo and its redo.
            client.Send(id => new RemoveWire(id, 93));
            client.Send(id => new Undo(id));
            client.WaitForAllCommands();
            client.Send(id => new Redo(id));
            var redone = client.WaitForAllCommands();
            Assert.Equal([201], redone.Topology.Parts.Single(part => part.Part.Id == Pot).ControlValues);
        }

        var saved = Assert.Single(data.ListCareers());
        using var reopened = new FakeClient(CoreMod.Loaded, career: null, data);
        reopened.Send(id => new OpenCareer(id, saved.Id));
        var opened = reopened.WaitForAllCommands();

        Assert.Equal([201], opened.Topology.Parts.Single(part => part.Part.Id == Pot).ControlValues);
    }
}
