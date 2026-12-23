using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Simulation;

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
            HardWiredNopTests.PlaceMainBuild(client);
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

    [Fact]
    public void A_saved_build_with_a_gradeless_standard_breadboard_and_plugged_parts_opens_as_it_was_built()
    {
        // Written before the Breadboard declared grades: no "grade" member on the board, the LED or the wire.
        Write("saves/career-1/career.json", """
            { "schemaVersion": 2, "mode": "career", "savedAt": "2026-12-14T12:00:00+00:00", "money": 8000,
              "inventory": [], "unlockedTechs": ["core.hard-wired-nop"], "workbenches": ["main"] }
            """);
        Write("saves/career-1/workbenches/main.json", """
            {
              "schemaVersion": 1,
              "parts": [
                { "id": 1, "part": "core.breadboard", "shape": "f9b3f45543bea5f8", "x": 0, "y": 0 },
                { "id": 2, "part": "core.led", "shape": "0d6ff0f1de229426", "x": 0, "y": 0,
                  "pins": [ { "pin": 1, "holder": 1, "hole": "a1" }, { "pin": 2, "holder": 1, "hole": "a5" } ] }
              ],
              "wires": [
                { "id": 3, "part": "core.wire", "shape": "078fbfbd9be8ae49",
                  "from": { "plugs": [ { "part": 1, "hole": "b1" } ] }, "to": { "plugs": [ { "part": 1, "hole": "b9" } ] } }
              ],
              "controls": []
            }
            """);

        var built = new Career();
        built.Inventory.Add("core.breadboard");
        built.Inventory.Add("core.led");
        built.Inventory.Add("core.wire");
        string expected;
        using (var live = new FakeClient(CoreMod.Loaded, built))
        {
            live.Send(id => new PlacePart(id, 1, "core.breadboard", null, new WorkbenchPoint(0, 0)));
            live.Send(id => new PlacePart(id, 2, "core.led", null, default, [new(1, 1, "a1"), new(2, 1, "a5")]));
            live.Send(id => new AddWire(id, 3, "core.wire", null, CircuitPoint.AtHole(1, "b1"), CircuitPoint.AtHole(1, "b9")));
            expected = Describe(live.WaitForAllCommands().Topology);
        }

        using var reopened = new FakeClient(CoreMod.Loaded, career: null, new DataFolder(_folder));
        reopened.Send(id => new OpenCareer(id, "career-1"));
        var opened = reopened.WaitForAllCommands();

        // The file names no grade, so the opened parts have none; the standard one is what none means.
        Assert.Equal(expected.Replace(" standard ", "  "), Describe(opened.Topology));
        Assert.Equal(3, opened.Topology.Parts.Length + opened.Topology.Wires.Length);
        Assert.DoesNotContain(reopened.Events, gameEvent => gameEvent is Rejected);
    }

    private void Write(string relativePath, string content)
    {
        var path = Path.Combine(_folder, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private static string Describe(Topology topology) => string.Join("\n", [
        .. topology.Parts.Select(part =>
            $"{part.Part.Id} {part.Part.PartId} {part.Part.Grade} {part.Part.Position} [{string.Join(", ", part.Part.PlantedPins)}] nets [{string.Join(",", part.NetOfPin)}]"),
        .. topology.Wires.Select(wire => $"{wire.Wire.Id} {wire.Wire.PartId} {wire.Wire.From} {wire.Wire.To}"),
    ]);
}
