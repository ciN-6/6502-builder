using RetroComputer.Game;
using RetroComputer.Game.Drawers;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The Control panel over a real logic loop run by hand: its sections follow the parts placed, a widget for each kind of
/// control, and it never does anything the workbench does not: same command, same value.
/// </summary>
public sealed class ControlPanelTests
{
    private const string English = """
        {
          "core.part.clock-module": "Clock module",
          "core.part.clock-module.frequency": "Frequency",
          "core.part.clock-module.frequency.1hz": "1 Hz",
          "core.part.clock-module.frequency.2hz": "2 Hz",
          "core.part.clock-module.frequency.5hz": "5 Hz",
          "core.part.clock-module.frequency.10hz": "10 Hz",
          "core.part.push-button": "Push-button",
          "core.part.potentiometer-10k": "Potentiometer",
          "core.ui.controls.numbered": "{part} {number}",
          "test.part.everything": "Everything"
        }
        """;

    private const string French = """
        {
          "core.part.push-button": "Bouton-poussoir",
          "core.ui.controls.numbered": "{part} {number}"
        }
        """;

    /// <summary>A part no mod of the game knows, with one control of each kind.</summary>
    private static readonly PartData Everything = new(
        "test.everything", "test.part.everything",
        [new(1, "1", PinKind.Passive), new(2, "2", PinKind.Passive)], new ModulePackage(2), new Money(10),
        controls:
        [
            new ControlData("pick", "test.control.pick", ControlKind.Selector, ["test.pos.a", "test.pos.b", "test.pos.c"]),
            new ControlData("flip", "test.control.flip", ControlKind.Switch),
            new ControlData("tap", "test.control.tap", ControlKind.PushButton),
            new ControlData("turn", "test.control.turn", ControlKind.Knob, knobPositions: 101, initialValue: 50),
        ]);

    private readonly ManualTime _time = new();
    private readonly Localizer _localizer = new();
    private readonly LoopChannels _channels;
    private readonly CareerViewModel _career;

    public ControlPanelTests()
    {
        _localizer.AddTable("en", English);
        _localizer.AddTable("fr", French);
        var registry = Registry();
        var career = new Career(new Money(100_000));
        career.Inventory.Add(ClockModule.Data.Id, ClockModule.Slow, 2);
        career.Inventory.Add(ClockModule.Data.Id, ClockModule.Fast);
        career.Inventory.Add(PushButton.Data.Id, 3);
        career.Inventory.Add(Potentiometer.Data.Id, 2);
        career.Inventory.Add(Everything.Id);
        career.Inventory.Add(TestParts.Chip.Id);
        _channels = new LoopChannels(registry, career);
        _career = new CareerViewModel(_localizer, mainMenu: () => { }, time: _time, channels: _channels, parts: registry);
        Frame();
    }

    private static PartRegistry Registry()
    {
        var registry = TestParts.Registry();
        registry.Register(PushButton.Data);
        registry.Register(Everything);
        return registry;
    }

    private ControlPanelViewModel Panel => _career.ControlPanel;

    private WorkbenchViewModel Workbench => _career.Workbench;

    private void Frame()
    {
        _channels.RequestSnapshot();
        if (_channels.TryTakeSnapshot(out var snapshot))
            _career.OnSnapshot(snapshot);
        while (_channels.TryTakeEvent(out var gameEvent))
            _career.OnEvent(gameEvent);
    }

    /// <summary>Drops a part on the bare workbench, in a row of its own, and returns its placed id.</summary>
    private int Place(string partId, string? grade = null)
    {
        var before = Workbench.Layout.Parts.Select(part => part.Part.Part.Id).ToHashSet();
        Workbench.DropPart(partId, new PaintPoint(300 + 1500 * before.Count, 6000), grade: grade);
        Frame();
        Frame();
        return Workbench.Layout.Parts.Select(part => part.Part.Part.Id).Single(id => !before.Contains(id));
    }

    private static string Json(DrawerLayout layout) => System.Text.Json.JsonSerializer.Serialize(layout);

    private void Remove(int placedId)
    {
        Workbench.RemoveAt(Workbench.Layout.Part(placedId)!.Bounds.Centre);
        Frame();
        Frame();
    }

    private ControlSectionViewModel Section(int placedId) => Panel.Sections.Single(section => section.PlacedId == placedId);

    private IEnumerable<string> Titles => Panel.Sections.Select(section => section.Title.Text);

    private List<SetControl> Sets() => [.. _channels.Sent.OfType<SetControl>()];

    [Fact]
    public void The_panel_is_a_panel_of_the_top_drawer_from_the_start_with_the_power_first_and_no_section_yet()
    {
        Assert.Equal(CorePanels.ControlPanel, _career.Drawers.Top.Tabs[0].Id);
        Assert.Same(Panel, _career.Drawers.Top.Tabs[0].Content);
        Assert.False(_career.Drawers.Top.IsOpen);
        Assert.Empty(Panel.Sections);
    }

    [Fact]
    public void A_clock_module_a_push_button_and_a_potentiometer_get_their_sections_in_the_order_they_were_placed()
    {
        Place(ClockModule.Data.Id, ClockModule.Slow);
        Place(PushButton.Data.Id);
        Place(Potentiometer.Data.Id);

        Assert.Equal(["Clock module", "Push-button", "Potentiometer"], Titles);
    }

    [Fact]
    public void A_part_removed_takes_its_section_and_undo_and_redo_bring_it_and_take_it_again()
    {
        Place(ClockModule.Data.Id, ClockModule.Slow);
        var button = Place(PushButton.Data.Id);
        Place(Potentiometer.Data.Id);

        Remove(button);
        Frame();
        Frame();
        Assert.Equal(["Clock module", "Potentiometer"], Titles);

        Workbench.Undo();
        Frame();
        Frame();
        Assert.Equal(["Clock module", "Push-button", "Potentiometer"], Titles);

        Workbench.Redo();
        Frame();
        Frame();
        Assert.Equal(["Clock module", "Potentiometer"], Titles);
    }

    [Fact]
    public void The_clock_module_shows_its_three_controls_and_at_the_slow_grade_the_list_stops_at_10_Hz()
    {
        var clock = Section(Place(ClockModule.Data.Id, ClockModule.Slow));

        Assert.Equal([ControlKind.Selector, ControlKind.Switch, ControlKind.PushButton], clock.Controls.Select(control => control.Kind));
        Assert.Equal(["1 Hz", "2 Hz", "5 Hz", "10 Hz"], clock.Controls[0].Positions.Select(position => position.Name.Text));
    }

    [Fact]
    public void At_the_fast_grade_the_list_goes_on_to_500_Hz()
    {
        var clock = Section(Place(ClockModule.Data.Id, ClockModule.Fast));

        Assert.Equal(ClockModule.Frequencies.Length, clock.Controls[0].Positions.Count);
    }

    [Fact]
    public void A_part_no_mod_of_the_game_knows_gets_a_section_with_a_widget_of_each_kind()
    {
        var section = Section(Place(Everything.Id));

        Assert.Equal("Everything", section.Title.Text);
        Assert.Equal([ControlKind.Selector, ControlKind.Switch, ControlKind.PushButton, ControlKind.Knob], section.Controls.Select(control => control.Kind));
        Assert.Equal(3, section.Controls[0].Positions.Count);
        Assert.Equal(50, section.Controls[3].Value);
    }

    [Fact]
    public void Identical_parts_are_numbered_and_taking_off_the_first_makes_the_second_the_first()
    {
        var first = Place(PushButton.Data.Id);
        Place(Potentiometer.Data.Id);
        var second = Place(PushButton.Data.Id);
        Assert.Equal(["Push-button 1", "Potentiometer", "Push-button 2"], Titles);

        Remove(first);
        Frame();
        Frame();
        Assert.Equal(["Potentiometer", "Push-button"], Titles);
        Assert.Equal(second, Panel.Sections[1].PlacedId);

        var third = Place(PushButton.Data.Id);
        Assert.Equal(["Potentiometer", "Push-button 1", "Push-button 2"], Titles);
        Assert.Equal(third, Panel.Sections[2].PlacedId);
    }

    [Fact]
    public void The_numbers_follow_the_language()
    {
        Place(PushButton.Data.Id);
        Place(PushButton.Data.Id);

        _localizer.Language = "fr";

        Assert.Equal(["Bouton-poussoir 1", "Bouton-poussoir 2"], Titles);
    }

    [Fact]
    public void Each_widget_sends_the_same_command_as_the_part_on_the_workbench_and_shows_what_the_snapshot_says()
    {
        var id = Place(Everything.Id);
        var section = Section(id);
        var (pick, flip, tap, turn) = (section.Controls[0], section.Controls[1], section.Controls[2], section.Controls[3]);

        pick.Positions[2].Choose();
        flip.Flip();
        tap.Press();
        Assert.True(tap.IsOn);
        tap.Release();
        turn.TakeKnob();
        turn.Turn(10);
        Frame();

        Assert.Equal(
            [("pick", 2), ("flip", 1), ("tap", 1), ("tap", 0), ("turn", 60)],
            Sets().Select(command => (command.ControlId, command.Value)));
        Assert.All(Sets(), command => Assert.Equal(id, command.PlacedId));
        // What the workbench draws from is the same value.
        Assert.Equal([2, 1, 0, 60], Workbench.Layout.Part(id)!.Part.ControlValues);
        Assert.Equal([2, 1, 0, 60], section.Controls.Select(control => control.Value));
    }

    [Fact]
    public void A_control_turned_on_the_workbench_changes_in_the_panel()
    {
        var id = Place(ClockModule.Data.Id, ClockModule.Slow);
        var clock = Workbench.Layout.Part(id)!;
        var switchAt = clock.Origin + ClockModule.Data.Controls[ClockModule.StepMode].Bounds!.Value.Centre;

        Assert.True(Workbench.PressControl(switchAt));
        Workbench.ReleaseControl();
        Frame();

        Assert.True(Section(id).Controls[ClockModule.StepMode].IsOn);
    }

    [Fact]
    public void A_selector_refuses_a_position_the_grade_keeps_shut()
    {
        var clock = Section(Place(ClockModule.Data.Id, ClockModule.Slow)).Controls[0];

        clock.Select(8);

        Assert.Empty(Sets());
        Assert.Equal(0, clock.Value);
    }

    [Fact]
    public void A_knob_turns_as_on_the_workbench_one_degree_a_pixel_a_quarter_with_Shift_and_stops_at_its_ends()
    {
        var turn = Section(Place(Everything.Id)).Controls[3];

        turn.TakeKnob();
        turn.Turn(8);
        Assert.Equal(58, turn.Value);
        turn.Turn(-4, fine: true);
        Assert.Equal(57, turn.Value);
        turn.Turn(1000);
        Assert.Equal(100, turn.Value);
        turn.Turn(-1000);
        Assert.Equal(0, turn.Value);
    }

    [Fact]
    public void A_push_button_released_twice_or_never_pressed_sends_nothing_more()
    {
        var tap = Section(Place(Everything.Id)).Controls[2];

        tap.Release();
        tap.Press();
        tap.Release();
        tap.Release();

        Assert.Equal([1, 0], Sets().Select(command => command.Value));
    }

    [Fact]
    public void Operating_a_control_from_the_panel_is_not_an_undo_step()
    {
        var id = Place(Everything.Id);
        var version = _career.CanUndo;
        var tip = _career.UndoTip.Message;

        Section(id).Controls[1].Flip();
        Section(id).Controls[0].Select(1);
        Frame();

        Assert.Equal(version, _career.CanUndo);
        Assert.Equal(tip, _career.UndoTip.Message);
        Workbench.Undo();
        Frame();
        Frame();
        // The undo took back the placement and nothing else: no control step was in the way.
        Assert.Empty(Workbench.Layout.Parts);
    }

    [Fact]
    public void The_panel_s_power_switch_and_the_top_bar_s_agree_both_ways_and_after_replaying_the_seed()
    {
        Assert.False(Panel.IsPowered);

        Panel.IsPowered = true;
        Frame();
        Assert.True(_career.IsPowered);
        _career.IsPowered = false;
        Frame();
        Assert.False(Panel.IsPowered);

        _career.IsPowered = true;
        Frame();
        Assert.True(Panel.IsPowered);
        _career.ReplaySameSeedCommand.Execute(null);
        Frame();
        Frame();
        Assert.True(_career.IsPowered);
        Assert.True(Panel.IsPowered);
    }

    [Fact]
    public void Pointing_at_a_section_highlights_its_part_on_the_workbench_and_leaving_it_clears_the_highlight()
    {
        var id = Place(PushButton.Data.Id);
        Assert.Empty(Workbench.Highlights.Parts);

        Section(id).Point(true);
        Assert.Equal([Workbench.Layout.Part(id)!.Bounds], Workbench.Highlights.Parts);

        Section(id).Point(false);
        Assert.Empty(Workbench.Highlights.Parts);
    }

    [Fact]
    public void Placing_a_part_does_not_bring_the_panel_to_the_front_nor_open_its_drawer()
    {
        _career.Drawers.OpenPanel(CorePanels.ControlPanel);
        _career.Drawers.Top.IsOpen = false;
        var layout = _career.Drawers.ToLayout();

        Place(PushButton.Data.Id);
        Place(Potentiometer.Data.Id);

        Assert.False(_career.Drawers.Top.IsOpen);
        Assert.Equal(Json(layout), Json(_career.Drawers.ToLayout()));
    }

    [Fact]
    public void Placing_a_part_does_not_change_the_tab_the_top_drawer_shows_once_an_instrument_shows_its_face()
    {
        _career.Drawers.Top.IsOpen = true;
        Assert.Equal(CorePanels.ControlPanel, _career.Drawers.Top.ActiveTab?.Id);

        Place(PushButton.Data.Id);

        Assert.Equal(CorePanels.ControlPanel, _career.Drawers.Top.ActiveTab?.Id);
    }
}
