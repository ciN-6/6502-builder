using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game.Drawers;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Look;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The Control panel in the real window, with the core mod and the real logic thread: a career saved before the panel
/// existed, with a clock module at the slow grade, two push-buttons and a potentiometer placed on the workbench.
/// </summary>
public sealed class ControlPanelViewTests : IDisposable
{
    private const string CareerId = "control-panel";
    private const int Clock = 1, ButtonOne = 2, ButtonTwo = 3, Pot = 4;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly SteppedLogic _logic;
    private readonly MainWindow _window;
    private readonly CareerViewModel _career;

    public ControlPanelViewTests()
    {
        var data = new DataFolder(_folder);
        SaveCareer(data);
        _logic = new SteppedLogic(data);
        _window = CurrentApp.CreateMainWindow(_logic, data);
        _window.Width = 1600;
        _window.Height = 1000;
        _window.Show();
        Click(_window, Find<Button>(_window, "ContinueButton"));
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        _career = Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);
        Until(() => _career.Workbench.Layout.Parts.Count == 4);
        OpenPanel();
    }

    public void Dispose()
    {
        _window.Close();
        _logic.Dispose();
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private DrawerView Top => Find<DrawerView>(_window, "TopDrawer");

    private void OpenPanel()
    {
        Click(_window, Tab(Top, CorePanels.ControlPanel)!);
        Until(() => _career.Drawers.Top.IsOpen && _window.GetVisualDescendants().OfType<ControlPanelView>().Any());
        Render();
    }

    private ControlPanelView PanelView => _window.GetVisualDescendants().OfType<ControlPanelView>().Single();

    private IReadOnlyList<TitledFrame> Frames => [.. PanelView.GetVisualDescendants().OfType<TitledFrame>()];

    private TitledFrame FrameOf(string title) => Frames.Single(frame => frame.Title == title);

    private static IEnumerable<T> In<T>(Visual root, string cssClass) where T : Control =>
        root.GetVisualDescendants().OfType<T>().Where(control => control.Classes.Contains(cssClass));

    private LaidPartOf Part(int id) => new(_career.Workbench, id);

    private sealed record LaidPartOf(RetroComputer.Presentation.Workbenches.WorkbenchViewModel Workbench, int Id)
    {
        public int Value(string control, PartData data) => Workbench.Layout.Part(Id)!.Part.ControlValues[data.ControlIndex(control)];
    }

    [AvaloniaFact]
    public void A_career_saved_before_the_panel_loads_with_it_in_the_top_drawer_and_its_sections_are_framed_in_placement_order()
    {
        Assert.Contains(_career.Drawers.Top.Tabs, tab => tab.Id == CorePanels.ControlPanel);
        Assert.Equal(
            ["Power", "Clock module", "Push-button 1", "Push-button 2", "Potentiometer, 10 kΩ"],
            Frames.Select(frame => frame.Title));
        // One common frame for every section, the power's included: a titled frame of the retro look.
        Assert.All(Frames, frame => Assert.Equal(typeof(TitledFrame), frame.GetType()));
        Screenshots.Save(_window, "control-panel.png");
    }

    [AvaloniaFact]
    public void A_career_saved_with_the_old_top_drawer_gets_the_panel_at_the_end_of_it_and_still_shows_its_own_tab()
    {
        var layout = _career.Drawers.ToLayout();
        var old = new DrawerLayout([.. layout.Drawers.Select(drawer => drawer.Side != DrawerSide.Top ? drawer : drawer with
        {
            Groups = [new TabGroupState([CorePanels.ArduinoMegaFace], CorePanels.ArduinoMegaFace, 1)],
        })]);

        var rearranged = _career.Drawers.Rearranged(old);

        Assert.Equal([CorePanels.ControlPanel], rearranged.Top.Tabs.Select(tab => tab.Id));
        Assert.Equal([CorePanels.ArduinoMegaFace, CorePanels.ControlPanel, CorePanels.ProgrammerFace], rearranged.ToLayout().Drawers.Single(drawer => drawer.Side == DrawerSide.Top).Groups[0].Panels);
    }

    [AvaloniaFact]
    public void The_clock_module_shows_its_three_controls_and_at_the_slow_grade_the_list_stops_at_10_Hz()
    {
        var clock = FrameOf("Clock module");

        Assert.Equal(["1 Hz", "2 Hz", "5 Hz", "10 Hz"], In<RadioButton>(clock, "position").Select(button => (string)button.Content!));
        Assert.Single(In<ToggleButton>(clock, "flip"));
        Assert.Single(In<HoldButton>(clock, "hold"));
    }

    [AvaloniaFact]
    public void Choosing_a_position_in_the_panel_turns_the_selector_on_the_workbench_and_back()
    {
        var clock = FrameOf("Clock module");

        Click(_window, In<RadioButton>(clock, "position").Single(button => (string)button.Content! == "5 Hz"));
        Until(() => Part(Clock).Value("frequency", ClockModule.Data) == 2);

        // And the other way round: the workbench's own selector, pressed, goes to the next position.
        var part = _career.Workbench.Layout.Part(Clock)!;
        Assert.True(_career.Workbench.PressControl(part.Origin + ClockModule.Data.Controls[ClockModule.Frequency].Bounds!.Value.Centre));
        _career.Workbench.ReleaseControl();
        Until(() => In<RadioButton>(clock, "position").Single(button => (string)button.Content! == "10 Hz").IsChecked == true);
    }

    [AvaloniaFact]
    public void The_switch_follows_the_workbench_and_flips_it()
    {
        var flip = In<ToggleButton>(FrameOf("Clock module"), "flip").Single();
        Assert.False(flip.IsChecked);

        Click(_window, flip);
        Until(() => Part(Clock).Value("step-mode", ClockModule.Data) == 1);
        Assert.True(flip.IsChecked);

        var part = _career.Workbench.Layout.Part(Clock)!;
        _career.Workbench.PressControl(part.Origin + ClockModule.Data.Controls[ClockModule.StepMode].Bounds!.Value.Centre);
        _career.Workbench.ReleaseControl();
        Until(() => flip.IsChecked == false);
    }

    [AvaloniaFact]
    public void A_push_button_is_on_while_held_and_released_with_the_pointer()
    {
        var hold = In<HoldButton>(FrameOf("Push-button 1"), "hold").Single();

        _window.MouseDown(Centre(_window, hold), MouseButton.Left);
        Until(() => Part(ButtonOne).Value("press", PushButton.Data) == 1);
        _window.MouseUp(Centre(_window, hold), MouseButton.Left);
        Until(() => Part(ButtonOne).Value("press", PushButton.Data) == 0);
        Assert.Equal(0, Part(ButtonTwo).Value("press", PushButton.Data));
    }

    [AvaloniaFact]
    public void A_push_button_is_also_released_when_the_pointer_loses_its_capture()
    {
        var hold = In<HoldButton>(FrameOf("Push-button 2"), "hold").Single();
        IPointer? pointer = null;
        hold.AddHandler(InputElement.PointerPressedEvent, (_, e) => pointer = e.Pointer, Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);

        _window.MouseDown(Centre(_window, hold), MouseButton.Left);
        Until(() => Part(ButtonTwo).Value("press", PushButton.Data) == 1);
        Assert.NotNull(pointer);
        pointer.Capture(null);

        Until(() => Part(ButtonTwo).Value("press", PushButton.Data) == 0);
        _window.MouseUp(Centre(_window, hold), MouseButton.Left);
        Frame();
        Assert.Equal(0, Part(ButtonTwo).Value("press", PushButton.Data));
    }

    [AvaloniaFact]
    public void A_push_button_is_also_released_when_another_tab_comes_to_the_front_while_it_is_held()
    {
        _career.Drawers.MovePanel(CorePanels.Shop, DrawerSide.Top);
        _career.Drawers.Top.SelectTabCommand.Execute(_career.Drawers.Top.Tabs.Single(tab => tab.Id == CorePanels.ControlPanel));
        Render();
        var hold = In<HoldButton>(FrameOf("Push-button 1"), "hold").Single();
        _window.MouseDown(Centre(_window, hold), MouseButton.Left);
        Until(() => Part(ButtonOne).Value("press", PushButton.Data) == 1);

        _career.Drawers.Top.SelectTabCommand.Execute(_career.Drawers.Top.Tabs.Single(tab => tab.Id == CorePanels.Shop));
        Render();

        Until(() => Part(ButtonOne).Value("press", PushButton.Data) == 0);
        _window.MouseUp(new Point(5, 5), MouseButton.Left);
    }

    [AvaloniaFact]
    public void The_knob_turns_with_the_same_gesture_as_on_the_workbench_and_shows_its_position()
    {
        var pot = FrameOf("Potentiometer, 10 kΩ");
        var dial = In<KnobDial>(pot, "dial").Single();
        var start = Part(Pot).Value("angle", Potentiometer.Data);
        var value = pot.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Classes.Contains("knob-value"));
        Assert.Equal(start.ToString(), value.Text);

        var from = Centre(_window, dial);
        _window.MouseDown(from, MouseButton.Left);
        _window.MouseMove(from + new Point(0, -20), RawInputModifiers.LeftMouseButton);
        _window.MouseUp(from + new Point(0, -20), MouseButton.Left);
        Until(() => Part(Pot).Value("angle", Potentiometer.Data) == start + 20);
        Assert.Equal((start + 20).ToString(), value.Text);

        // With Shift a pixel is a quarter of a degree.
        _window.MouseDown(from, MouseButton.Left, RawInputModifiers.Shift);
        _window.MouseMove(from + new Point(40, 0), RawInputModifiers.LeftMouseButton | RawInputModifiers.Shift);
        _window.MouseUp(from + new Point(40, 0), MouseButton.Left, RawInputModifiers.Shift);
        Until(() => Part(Pot).Value("angle", Potentiometer.Data) == start + 30);
    }

    [AvaloniaFact]
    public void The_power_switch_of_the_panel_and_the_top_bar_s_agree_also_after_replaying_the_same_seed()
    {
        var panel = In<ToggleButton>(FrameOf("Power"), "power-switch").Single();
        var bar = Find<ToggleButton>(_window, "PowerSwitch");

        Click(_window, panel);
        Until(() => _career.IsPowered && bar.IsChecked == true && panel.IsChecked == true);

        Click(_window, bar);
        Until(() => !_career.IsPowered && panel.IsChecked == false);

        Click(_window, panel);
        Until(() => bar.IsChecked == true);
        Click(_window, Find<Button>(_window, "ReplaySameSeedButton"));
        Until(() => _career.IsPowered);
        Settle();
        Assert.Equal(true, bar.IsChecked);
        Assert.Equal(true, panel.IsChecked);
    }

    [AvaloniaFact]
    public void Pointing_at_a_section_highlights_its_part_on_the_workbench()
    {
        var frame = FrameOf("Push-button 2");

        _window.MouseMove(Centre(_window, frame), RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal([_career.Workbench.Layout.Part(ButtonTwo)!.Bounds], _career.Workbench.Highlights.Parts);

        _window.MouseMove(new Point(800, 700), RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(_career.Workbench.Highlights.Parts);
    }

    [AvaloniaFact]
    public void The_texts_come_in_French_from_the_core_mod_s_tables()
    {
        _career.Drawers.Top.IsOpen = true;
        var localizer = CurrentApp.Localizer;
        localizer.Language = "fr";
        Render();

        Assert.Equal("Alimentation", Frames[0].Title);
        Assert.Contains(Frames, frame => frame.Title == "Bouton-poussoir 1");
        localizer.Language = "en";
    }

    /// <summary>A career as saved before the Control panel: no layout of drawers at all.</summary>
    private static void SaveCareer(DataFolder data)
    {
        var careerFile = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["mode"] = "career",
            ["savedAt"] = "2026-12-15T00:00:00+00:00",
            ["money"] = 13000,
            ["inventory"] = new JsonObject { ["core.wire"] = 80 },
            ["unlockedTechs"] = new JsonArray("core.hard-wired-nop"),
            ["equipmentGrades"] = new JsonObject { ["core.clock-module"] = "slow" },
            ["workbenches"] = new JsonArray("main"),
        };
        JsonObject Placed(int id, PartData part, string? grade, int x, int y)
        {
            var placed = new JsonObject { ["id"] = id, ["part"] = part.Id, ["shape"] = ShapeFingerprint.Of(part, grade), ["x"] = x, ["y"] = y };
            if (grade is not null)
                placed["grade"] = grade;
            return placed;
        }
        var workbench = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["parts"] = new JsonArray(
                Placed(Clock, ClockModule.Data, ClockModule.Slow, 0, 0),
                Placed(ButtonOne, PushButton.Data, null, 2500, 0),
                Placed(ButtonTwo, PushButton.Data, null, 4500, 0),
                Placed(Pot, Potentiometer.Data, null, 6500, 0)),
            ["wires"] = new JsonArray(),
            ["controls"] = new JsonArray(),
        };
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        File.WriteAllText(data.CareerFile(CareerId), careerFile.ToJsonString());
        File.WriteAllText(data.WorkbenchFile(CareerId, "main"), workbench.ToJsonString());
    }
}
