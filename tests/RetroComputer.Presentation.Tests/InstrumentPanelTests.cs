using RetroComputer.Game;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The Console and the Arduino Mega's face in the career's drawers: the Console appears when the tech that opens it
/// unlocks, the face once the Arduino is placed, and a click on the Arduino opens its face in the top drawer.
/// </summary>
public sealed class InstrumentPanelTests
{
    private const string BusMonitor = "test.bus-monitor";
    private readonly LoopChannels _channels;
    private readonly CareerViewModel _career;

    public InstrumentPanelTests()
    {
        var registry = TestParts.Registry();
        // Placing the 74HC00 unlocks the tech that puts the Arduino on sale and opens the Console.
        var techs = new TechTree(
            [
                new TechData(BusMonitor, "test.tech.bus-monitor", [new PartPlaced(TestParts.Chip.Id)],
                    unlockedParts: [new UnlockedPart(ArduinoMega.Data.Id, Sale: SaleMoment.Unlock)], panels: [CorePanels.Console, "test.unknown-panel"]),
            ],
            registry);
        var career = TestParts.Career();
        career.Inventory.Add(ArduinoMega.Data.Id);
        _channels = new LoopChannels(registry, career, techs: techs);
        var localizer = new Localizer();
        localizer.AddTable("en", TestParts.Names);
        _career = new CareerViewModel(localizer, mainMenu: () => { }, channels: _channels, parts: registry, techs: techs);
        Frame();
    }

    private void Frame()
    {
        _channels.RequestSnapshot();
        if (_channels.TryTakeSnapshot(out var snapshot))
            _career.OnSnapshot(snapshot);
        while (_channels.TryTakeEvent(out var gameEvent))
            _career.OnEvent(gameEvent);
    }

    private WorkbenchViewModel Workbench => _career.Workbench;

    private void Drop(string partId, PaintPoint at)
    {
        Workbench.DropPart(partId, at);
        Frame();
        Frame();
    }

    private static PaintPoint Hole(string name)
    {
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == name);
        return new PaintPoint(hole.XMils, hole.YMils);
    }

    private LaidPart Placed(string partId) => Workbench.Layout.Parts.Single(part => part.Part.Part.PartId == partId);

    [Fact]
    public void The_Console_appears_in_the_bottom_drawer_when_the_tech_that_opens_it_unlocks()
    {
        Assert.Empty(_career.Drawers.Bottom.Tabs);

        Drop(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Drop(TestParts.Chip.Id, Hole("f10") + new PaintPoint(300, -150));

        var console = Assert.Single(_career.Drawers.Bottom.Tabs);
        Assert.Equal(CorePanels.Console, console.Id);
        Assert.Same(_career.Console, console.Content);
        Assert.Empty(_career.Drawers.Top.Tabs);
    }

    [Fact]
    public void The_face_appears_once_the_Arduino_is_placed_and_a_click_on_it_opens_it_in_the_top_drawer()
    {
        Drop(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Drop(TestParts.Chip.Id, Hole("f10") + new PaintPoint(300, -150));
        Assert.Empty(_career.Drawers.Top.Tabs);

        Drop(ArduinoMega.Data.Id, new PaintPoint(3000, -2500));
        var face = Assert.Single(_career.Drawers.Top.Tabs);
        Assert.Equal(CorePanels.ArduinoMegaFace, face.Id);
        Assert.Same(_career.ArduinoFace, face.Content);
        Assert.False(_career.Drawers.Top.IsOpen);
        Assert.Equal(ArduinoMega.PinCount, _career.ArduinoFace.Pins.Count);

        // A click on the 74HC00 opens nothing; one on the Arduino's board opens its face.
        Workbench.Select(Placed(TestParts.Chip.Id).Bounds.Centre);
        Assert.False(_career.Drawers.Top.IsOpen);
        Workbench.Select(Placed(ArduinoMega.Data.Id).Bounds.Centre);

        Assert.True(_career.Drawers.Top.IsOpen);
        Assert.Equal(CorePanels.ArduinoMegaFace, _career.Drawers.Top.ActiveTab?.Id);
    }

    [Fact]
    public void A_click_on_the_Arduino_opens_its_face_wherever_the_player_moved_it()
    {
        Drop(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Drop(TestParts.Chip.Id, Hole("f10") + new PaintPoint(300, -150));
        Drop(ArduinoMega.Data.Id, new PaintPoint(3000, -2500));
        _career.Drawers.MovePanel(CorePanels.ArduinoMegaFace, Game.Drawers.DrawerSide.Right);
        _career.Drawers.Right.SelectTabCommand.Execute(_career.Drawers.Right.Tabs[0]);

        Workbench.Select(Placed(ArduinoMega.Data.Id).Bounds.Centre);

        Assert.Equal(CorePanels.ArduinoMegaFace, _career.Drawers.Right.ActiveTab?.Id);
        Assert.True(_career.Drawers.Right.IsOpen);
        Assert.Empty(_career.Drawers.Top.Tabs);
    }

    [Fact]
    public void The_face_goes_when_the_Arduino_is_removed_and_comes_back_when_one_is_placed_again()
    {
        Drop(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Drop(TestParts.Chip.Id, Hole("f10") + new PaintPoint(300, -150));
        Drop(ArduinoMega.Data.Id, new PaintPoint(3000, -2500));
        Assert.Single(_career.Drawers.Top.Tabs);

        Workbench.Select(Placed(ArduinoMega.Data.Id).Bounds.Centre);
        Workbench.RemoveSelected();
        Frame();
        Frame();
        Assert.Empty(_career.Drawers.Top.Tabs);
        Assert.Null(_career.Drawers.Top.ActiveTab);

        Drop(ArduinoMega.Data.Id, new PaintPoint(3000, -2500));
        var face = Assert.Single(_career.Drawers.Top.Tabs);
        Assert.Equal(CorePanels.ArduinoMegaFace, face.Id);
        Assert.Same(_career.ArduinoFace, face.Content);
    }
}
