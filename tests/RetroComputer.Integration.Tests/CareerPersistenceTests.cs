using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;

namespace RetroComputer.Integration.Tests;

/// <summary>A career saved and opened again through the three channels, on the real logic thread, with the core mod.</summary>
public sealed class CareerPersistenceTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void The_main_build_of_the_bare_processor_saved_comes_back_in_a_new_logic_thread_switched_off()
    {
        var data = new DataFolder(_folder);
        (string Topology, CareerSummary Career, ulong Seed) built;
        using (var client = new FakeClient(CoreMod.Loaded, career: null, data))
        {
            client.Send(id => new NewCareer(id));
            TheBareProcessorTests.PlaceMainBuild(client);
            client.Send(id => new SetPower(id, On: true));
            var on = client.WaitForAllCommands(snapshot => snapshot.SimulatedTime > 0);
            Assert.True(on.IsPowered);
            Assert.Equal(3, on.Topology.Parts.Length);
            built = (Describe(on.Topology), on.Career, on.Seed);
        }

        // Quitting saved the career: it opens in a new logic thread, as from the main menu.
        var saved = Assert.Single(data.ListCareers());
        Assert.Equal(SavedCareerStatus.Ready, saved.Status);
        using var reopened = new FakeClient(CoreMod.Loaded, career: null, data);
        var open = reopened.Send(id => new OpenCareer(id, saved.Id));
        var opened = reopened.WaitForAllCommands();

        Assert.False(opened.IsPowered);
        Assert.Equal(0, opened.SimulatedTime);
        Assert.Equal(built.Topology, Describe(opened.Topology));
        Assert.Equal(built.Career.Inventory, opened.Career.Inventory);
        Assert.Equal(built.Career.Money, opened.Career.Money);
        Assert.Equal(built.Career.UnlockedTechs, opened.Career.UnlockedTechs);
        Assert.Equal(built.Seed, opened.Seed);
        var careerOpened = Assert.IsType<CareerOpened>(Assert.Single(reopened.Events));
        Assert.Equal(open, careerOpened.CommandId);

        // No tech is handed out twice.
        Assert.DoesNotContain(reopened.Events, gameEvent => gameEvent is TechUnlocked);
    }

    private static string Describe(Topology topology) => string.Join("\n", [
        .. topology.Parts.Select(part =>
            $"{part.Part.Id} {part.Part.PartId} {part.Part.Grade} {part.Part.Position} [{string.Join(", ", part.Part.PlantedPins)}] nets [{string.Join(",", part.NetOfPin)}]"),
        .. topology.Wires.Select(wire => $"{wire.Wire.Id} {wire.Wire.PartId} {wire.Wire.From} {wire.Wire.To}"),
    ]);
}
