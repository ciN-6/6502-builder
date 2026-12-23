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
/// unlocks, the face once the Arduino is placed, and a click on the Arduino only selects it: the player opens the face by
/// its tab.
/// </summary>
public sealed class InstrumentPanelTests
{
    private const string BusMonitor = "test.bus-monitor";
    private readonly LoopChannels _channels;
    private readonly CareerViewModel _career;

    public InstrumentPanelTests()
    {
        var registry = TestParts.Registry();
        // The tech that puts the Arduino on sale and opens the Console unlocks with the career.
        var techs = new TechTree(
            [
                new TechData(BusMonitor, "test.tech.bus-monitor", [],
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
        var console = Assert.Single(_career.Drawers.Bottom.Tabs);
        Assert.Equal(CorePanels.Console, console.Id);
        Assert.Same(_career.Console, console.Content);
        Assert.Equal([CorePanels.ControlPanel], _career.Drawers.Top.Tabs.Select(tab => tab.Id));
    }

    [Fact]
    public void The_face_appears_once_the_Arduino_is_placed_and_a_click_on_it_only_selects_it()
    {
        Drop(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Drop(TestParts.Chip.Id, Hole("f10") + new PaintPoint(300, -150));
        Assert.DoesNotContain(_career.Drawers.Top.Tabs, tab => tab.Id == CorePanels.ArduinoMegaFace);

        Drop(ArduinoMega.Data.Id, new PaintPoint(3000, -2500));
        var face = Assert.Single(_career.Drawers.Top.Tabs, tab => tab.Id == CorePanels.ArduinoMegaFace);
        Assert.Equal(CorePanels.ArduinoMegaFace, face.Id);
        Assert.Same(_career.ArduinoFace, face.Content);
        Assert.False(_career.Drawers.Top.IsOpen);
        Assert.Equal(ArduinoMega.PinCount, _career.ArduinoFace.Pins.Count);

        // A click on the Arduino's board selects it and leaves the drawer folded; the face opens by its tab.
        var arduino = Placed(ArduinoMega.Data.Id);
        Workbench.Select(arduino.Bounds.Centre);

        Assert.Equal(arduino.Part.Part.Id, Workbench.Selected?.PlacedId);
        Assert.False(_career.Drawers.Top.IsOpen);

        _career.Drawers.Top.SelectTabCommand.Execute(face);
        Assert.True(_career.Drawers.Top.IsOpen);
        Assert.Equal(CorePanels.ArduinoMegaFace, _career.Drawers.Top.ActiveTab?.Id);
    }

    [Fact]
    public void A_click_on_the_Arduino_leaves_the_active_tab_of_the_drawer_the_player_moved_its_face_to()
    {
        Drop(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Drop(TestParts.Chip.Id, Hole("f10") + new PaintPoint(300, -150));
        Drop(ArduinoMega.Data.Id, new PaintPoint(3000, -2500));
        _career.Drawers.MovePanel(CorePanels.ArduinoMegaFace, Game.Drawers.DrawerSide.Right);
        var other = _career.Drawers.Right.Tabs.First(tab => tab.Id != CorePanels.ArduinoMegaFace);
        if (_career.Drawers.Right.ActiveTab != other || !_career.Drawers.Right.IsOpen)
            _career.Drawers.Right.SelectTabCommand.Execute(other);
        Assert.True(_career.Drawers.Right.IsOpen);

        Workbench.Select(Placed(ArduinoMega.Data.Id).Bounds.Centre);

        Assert.Same(other, _career.Drawers.Right.ActiveTab);
        Assert.True(_career.Drawers.Right.IsOpen);

        var face = _career.Drawers.Right.Tabs.Single(tab => tab.Id == CorePanels.ArduinoMegaFace);
        _career.Drawers.Right.SelectTabCommand.Execute(face);
        Assert.Same(face, _career.Drawers.Right.ActiveTab);
        Assert.Equal([CorePanels.ControlPanel], _career.Drawers.Top.Tabs.Select(tab => tab.Id));
    }

    [Fact]
    public void The_face_goes_when_the_Arduino_is_removed_and_comes_back_when_one_is_placed_again()
    {
        Drop(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Drop(TestParts.Chip.Id, Hole("f10") + new PaintPoint(300, -150));
        Drop(ArduinoMega.Data.Id, new PaintPoint(3000, -2500));
        Assert.Equal([CorePanels.ControlPanel, CorePanels.ArduinoMegaFace], _career.Drawers.Top.Tabs.Select(tab => tab.Id));

        Workbench.Select(Placed(ArduinoMega.Data.Id).Bounds.Centre);
        Workbench.RemoveSelected();
        Frame();
        Frame();
        Assert.Equal([CorePanels.ControlPanel], _career.Drawers.Top.Tabs.Select(tab => tab.Id));
        Assert.Equal(CorePanels.ControlPanel, _career.Drawers.Top.ActiveTab?.Id);

        Drop(ArduinoMega.Data.Id, new PaintPoint(3000, -2500));
        var face = Assert.Single(_career.Drawers.Top.Tabs, tab => tab.Id == CorePanels.ArduinoMegaFace);
        Assert.Same(_career.ArduinoFace, face.Content);
    }

    [Fact]
    public void A_face_the_player_closed_stays_closed_when_its_instrument_is_removed_and_placed_again()
    {
        Drop(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Drop(TestParts.Chip.Id, Hole("f10") + new PaintPoint(300, -150));
        Drop(ArduinoMega.Data.Id, new PaintPoint(3000, -2500));
        Assert.Contains(_career.Drawers.ViewMenu, item => item.Id == CorePanels.ArduinoMegaFace && item.IsOpen);

        _career.Drawers.ClosePanel(CorePanels.ArduinoMegaFace);
        Assert.DoesNotContain(_career.Drawers.Top.Tabs, tab => tab.Id == CorePanels.ArduinoMegaFace);
        Assert.Contains(_career.Drawers.ViewMenu, item => item.Id == CorePanels.ArduinoMegaFace && !item.IsOpen);

        Workbench.Select(Placed(ArduinoMega.Data.Id).Bounds.Centre);
        Workbench.RemoveSelected();
        Frame();
        Frame();
        Assert.DoesNotContain(_career.Drawers.ViewMenu, item => item.Id == CorePanels.ArduinoMegaFace);

        Drop(ArduinoMega.Data.Id, new PaintPoint(3000, -2500));
        Assert.DoesNotContain(_career.Drawers.Top.Tabs, tab => tab.Id == CorePanels.ArduinoMegaFace);
        Assert.Contains(_career.Drawers.ViewMenu, item => item.Id == CorePanels.ArduinoMegaFace && !item.IsOpen);
    }

    [Fact]
    public void A_panel_a_tech_opened_and_the_player_closed_stays_closed_after_the_career_is_opened_again()
    {
        _career.Drawers.ClosePanel(CorePanels.Console);
        var layout = _career.Drawers.ToLayout();

        _career.OnCareerOpened(layout);
        Frame();

        Assert.Empty(_career.Drawers.Bottom.Tabs);
        Assert.Equal([CorePanels.Console], _career.Drawers.ClosedPanels);
        Assert.Contains(_career.Drawers.ViewMenu, item => item.Id == CorePanels.Console && !item.IsOpen);
    }

    [Fact]
    public void Choosing_a_tech_reopens_the_Instruction_panel_the_player_closed()
    {
        var instruction = _career.Drawers.Right.Tabs.Single(tab => tab.Id == CorePanels.Instruction);
        instruction.CloseCommand.Execute(null);
        Assert.DoesNotContain(_career.Drawers.Right.Tabs, tab => tab.Id == CorePanels.Instruction);

        _career.TechTree.Techs.Single(tech => tech.TechId == BusMonitor).ChooseCommand.Execute(null);

        Assert.Contains(_career.Drawers.Right.Tabs, tab => tab.Id == CorePanels.Instruction);
        Assert.Empty(_career.Drawers.ClosedPanels);
    }
}
