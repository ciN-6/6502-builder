using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.View.Look;
using RetroComputer.View.Screens;
using RetroComputer.View.Workbenches;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// Giving a placed part a <b>Name</b> in the real window, with the core mod and the real logic thread: the three gestures (the
/// context menu's "Rename" before "Datasheet", F2, a double click on its section's title in the Control panel), Enter and Escape,
/// and what shows on the workbench and in the panel. A career saved before Names existed (two push-buttons, no Name) loads.
/// </summary>
public sealed class RenamePartViewTests : IDisposable
{
    private const string CareerId = "rename-part";
    private const int ButtonOne = 2, ButtonTwo = 3, Lamp = 4, Chip = 5;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly SteppedLogic _logic;
    private readonly MainWindow _window;
    private readonly CareerViewModel _career;

    public RenamePartViewTests()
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
        Click(_window, Tab(Find<DrawerView>(_window, "TopDrawer"), CorePanels.ControlPanel)!);
        Until(() => _career.Drawers.Top.IsOpen && _window.GetVisualDescendants().OfType<ControlPanelView>().Any());
        Click(_window, Find<Button>(_window, "ZoomToFitButton"));
        Render();
    }

    public void Dispose()
    {
        _window.Close();
        _logic.Dispose();
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private WorkbenchViewModel Workbench => _career.Workbench;

    private WorkbenchView View => Find<WorkbenchView>(_window, "Workbench");

    private IEnumerable<string?> Titles => _window.GetVisualDescendants().OfType<ControlPanelView>().Single().GetVisualDescendants().OfType<TitledFrame>().Select(frame => frame.Title);

    private string? NameOf(int id) => Workbench.Layout.Part(id)!.Part.Part.Name;

    private Point OnScreen(PaintPoint at)
    {
        var (x, y) = Workbench.ToViewport(at);
        return Find<Control>(View, "Viewport").TranslatePoint(new Point(x, y), _window)!.Value;
    }

    private Point CentreOf(int id) => OnScreen(Workbench.Layout.Part(id)!.Bounds.Centre);

    private TextBox WorkbenchBox => Find<TextBox>(View, "RenameBox");

    private static void Type(TextBox box, string text)
    {
        box.Text = text;
        Dispatcher.UIThread.RunJobs();
    }

    private void Press(Key key, PhysicalKey physical)
    {
        _window.KeyPress(key, RawInputModifiers.None, physical, null);
        Dispatcher.UIThread.RunJobs();
        Until(() => true);
    }

    private ContextMenu OpenMenuOn(int id)
    {
        var at = CentreOf(id);
        _window.MouseDown(at, MouseButton.Right);
        _window.MouseUp(at, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        return View.PartMenu!;
    }

    private void Invoke(ContextMenu menu, string cssClass)
    {
        var item = menu.Items.OfType<MenuItem>().Single(item => item.Classes.Contains(cssClass));
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Render();
    }

    private void Select(int id) => Click(_window, CentreOf(id));

    [AvaloniaFact]
    public void A_career_saved_before_Names_loads_and_a_name_saved_shows_in_the_panel_and_on_the_workbench()
    {
        Assert.Equal("Reset", NameOf(ButtonOne));
        Assert.Null(NameOf(ButtonTwo));
        Assert.Equal(["Power", "Reset", "Push-button"], Titles);
    }

    [AvaloniaFact]
    public void The_context_menu_of_a_part_has_Rename_first_then_Datasheet_and_Rename_opens_a_field_with_its_name_up_to_24_characters()
    {
        var menu = OpenMenuOn(ButtonTwo);

        Assert.Equal(["Rename", "Datasheet"], menu.Items.OfType<MenuItem>().Select(item => (string?)item.Header));
        Invoke(menu, "rename");
        Settle(0.1);

        Assert.True(WorkbenchBox.IsVisible);
        Assert.Equal(24, WorkbenchBox.MaxLength);
        Assert.Equal(ButtonTwo, Workbench.Renaming!.PlacedId);
    }

    [AvaloniaFact]
    public void Enter_gives_the_name_which_shows_at_once_in_both_places_and_Escape_changes_nothing()
    {
        Invoke(OpenMenuOn(ButtonTwo), "rename");
        Settle(0.1);
        Type(WorkbenchBox, "  Run  ");
        Press(Key.Enter, PhysicalKey.Enter);
        Until(() => NameOf(ButtonTwo) is not null);

        Assert.Equal("Run", NameOf(ButtonTwo));
        Assert.False(WorkbenchBox.IsVisible);
        Assert.Contains("Run", Titles);
        Assert.DoesNotContain("Push-button 1", Titles);

        Invoke(OpenMenuOn(ButtonTwo), "rename");
        Settle(0.1);
        Type(WorkbenchBox, "Never");
        Press(Key.Escape, PhysicalKey.Escape);
        Settle(0.1);

        Assert.Null(Workbench.Renaming);
        Assert.False(WorkbenchBox.IsVisible);
        Assert.Equal("Run", NameOf(ButtonTwo));
    }

    [AvaloniaFact]
    public void F2_renames_the_part_selected_and_does_nothing_with_none()
    {
        Press(Key.F2, PhysicalKey.F2);
        Assert.Null(Workbench.Renaming);

        Select(Lamp);
        Press(Key.F2, PhysicalKey.F2);
        Settle(0.1);

        Assert.Equal(Lamp, Workbench.Renaming!.PlacedId);
        Assert.True(WorkbenchBox.IsVisible);
        Type(WorkbenchBox, "Power");
        Press(Key.Enter, PhysicalKey.Enter);
        Until(() => NameOf(Lamp) == "Power");
    }

    [AvaloniaFact]
    public void An_empty_field_gives_the_model_s_name_back()
    {
        Invoke(OpenMenuOn(ButtonOne), "rename");
        Settle(0.1);
        Assert.Equal("Reset", WorkbenchBox.Text);
        Type(WorkbenchBox, "");
        Press(Key.Enter, PhysicalKey.Enter);
        Until(() => NameOf(ButtonOne) is null);

        Assert.Equal(["Push-button 1", "Push-button 2"], Titles.Where(title => title!.StartsWith("Push", StringComparison.Ordinal)));
    }

    private TitledFrame FrameOf(string title) =>
        _window.GetVisualDescendants().OfType<ControlPanelView>().Single().GetVisualDescendants().OfType<TitledFrame>().Single(frame => frame.Title == title);

    private static TextBlock TitleOf(TitledFrame frame) => frame.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "PART_Title");

    [AvaloniaFact]
    public void A_double_click_on_the_title_of_a_section_turns_it_into_a_field_and_Enter_gives_the_name()
    {
        var frame = FrameOf("Push-button");
        var section = frame.FindAncestorOfType<ControlSectionView>()!;
        section.DoubleClickTime = TimeSpan.FromSeconds(30);
        var title = Centre(_window, TitleOf(frame));

        Click(_window, title);
        var box = section.GetVisualDescendants().OfType<TextBox>().First(text => text.Name == "RenameBox");
        Assert.False(box.IsVisible);
        Click(_window, title);
        Settle(0.1);

        Assert.True(box.IsVisible);
        Assert.Equal(24, box.MaxLength);
        Assert.Equal(RenameOrigin.ControlPanel, Workbench.Renaming!.Origin);
        Assert.False(WorkbenchBox.IsVisible);
        box.Text = "Start";
        _window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Dispatcher.UIThread.RunJobs();
        Until(() => NameOf(ButtonTwo) == "Start");

        Assert.False(box.IsVisible);
        Assert.Contains("Start", Titles);
    }

    [AvaloniaFact]
    public void A_single_click_on_the_title_and_Escape_in_the_field_rename_nothing()
    {
        var frame = FrameOf("Push-button");
        var section = frame.FindAncestorOfType<ControlSectionView>()!;
        section.DoubleClickTime = TimeSpan.FromSeconds(30);
        var title = Centre(_window, TitleOf(frame));

        Click(_window, title);
        Assert.Null(Workbench.Renaming);
        Click(_window, title);
        Settle(0.1);
        var box = section.GetVisualDescendants().OfType<TextBox>().First(text => text.Name == "RenameBox");
        box.Text = "Never";
        _window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Dispatcher.UIThread.RunJobs();
        Settle(0.1);

        Assert.Null(NameOf(ButtonTwo));
        Assert.False(box.IsVisible);
        Assert.Null(Workbench.Renaming);
    }

    [AvaloniaFact]
    public void A_chip_and_an_LED_can_both_be_named()
    {
        Workbench.BeginRename(Chip);
        Workbench.Renaming!.Text = "Boot ROM";
        Workbench.CommitRename();
        Workbench.BeginRename(Lamp);
        Workbench.Renaming!.Text = "Power";
        Workbench.CommitRename();
        Until(() => NameOf(Chip) == "Boot ROM" && NameOf(Lamp) == "Power");
        Render();

        Assert.Equal("Boot ROM", NameOf(Chip));
        Assert.Equal("Power", NameOf(Lamp));
    }

    [AvaloniaFact]
    public void A_part_named_says_its_model_s_name_under_the_pointer()
    {
        var at = Workbench.Layout.Part(ButtonOne)!.Bounds.Centre;

        Assert.Equal("core.part.push-button", Workbench.ModelNameKeyOfNamedPartAt(at));
        Assert.Null(Workbench.ModelNameKeyOfNamedPartAt(Workbench.Layout.Part(ButtonTwo)!.Bounds.Centre));
        Assert.Null(Workbench.ModelNameKeyOfNamedPartAt(new PaintPoint(-9000, -9000)));
    }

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
            ["workbenches"] = new JsonArray("main"),
        };
        JsonObject Placed(int id, PartData part, int x, int y, string? name = null)
        {
            var placed = new JsonObject { ["id"] = id, ["part"] = part.Id, ["shape"] = ShapeFingerprint.Of(part, null), ["x"] = x, ["y"] = y };
            if (name is not null)
                placed["name"] = name;
            return placed;
        }
        var workbench = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["parts"] = new JsonArray(
                Placed(ButtonOne, PushButton.Data, 0, 0, "Reset"),
                Placed(ButtonTwo, PushButton.Data, 2000, 0),
                Placed(Lamp, Led.Data, 4000, 0),
                Placed(Chip, At28C256.Data, 6000, 0)),
            ["wires"] = new JsonArray(),
            ["controls"] = new JsonArray(),
        };
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        File.WriteAllText(data.CareerFile(CareerId), careerFile.ToJsonString());
        File.WriteAllText(data.WorkbenchFile(CareerId, "main"), workbench.ToJsonString());
    }
}
