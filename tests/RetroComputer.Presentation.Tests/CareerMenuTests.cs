using RetroComputer.Game.Drawers;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The main menu's careers, "Continue", and a career coming back as the player left it, drawers included, with the
/// real logic loop saving to a data folder.
/// </summary>
public sealed class CareerMenuTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly DataFolder _data;
    private readonly Localizer _localizer = new();

    public CareerMenuTests()
    {
        _data = new DataFolder(_folder.Path);
        _localizer.AddTable("en", """
            {
              "core.ui.menu.career": "{career}, saved {saved}",
              "core.ui.menu.career-newer": "{career}: saved by a newer version of the game",
              "core.ui.menu.career-unreadable": "{career}: cannot be read",
              "core.rejected.save-unknown-part": "The career holds {part}, which no mod loaded provides."
            }
            """);
    }

    public void Dispose() => _folder.Dispose();

    /// <summary>A game started on the data folder: a logic loop run by hand and the shell over it, on the main menu.</summary>
    private (LoopChannels Channels, ShellViewModel Shell) Start(Game.PartRegistry? registry = null)
    {
        registry ??= TestParts.Registry();
        var channels = new LoopChannels(registry, career: null, newCareer: TestParts.Career, _data);
        return (channels, new ShellViewModel(_localizer, quit: () => { }, channels, registry, new ManualTime(), _data));
    }

    private static void Frames(ShellViewModel shell, int count = 3)
    {
        for (var i = 0; i < count; i++)
        {
            shell.TakeEvents();
            shell.TryTakeSnapshot(out _);
            shell.RequestSnapshot();
        }
    }

    private static MainMenuViewModel Menu(ShellViewModel shell) => Assert.IsType<MainMenuViewModel>(shell.CurrentScreen);

    private static CareerViewModel Career(ShellViewModel shell) => Assert.IsType<CareerViewModel>(shell.CurrentScreen);

    /// <summary>A career played then left by quitting the game: a new career with one breadboard placed, and whatever <paramref name="play"/> does.</summary>
    private void PlayAndQuit(Action<CareerViewModel>? play = null)
    {
        var (channels, shell) = Start();
        Menu(shell).NewCareerCommand.Execute(null);
        Frames(shell);
        Career(shell).Workbench.DropPart(Breadboard.Data.Id, new Modding.PaintPoint(0, 0));
        play?.Invoke(Career(shell));
        Frames(shell);
        channels.Quit();
    }

    [Fact]
    public void Opening_the_save_folder_creates_it_when_missing_and_passes_its_path()
    {
        var opened = new List<string>();
        var shell = new ShellViewModel(_localizer, quit: () => { }, data: _data, openFolder: opened.Add);
        Assert.False(Directory.Exists(_data.SavesFolder));
        Assert.True(Menu(shell).CanOpenSaveFolder);

        Menu(shell).OpenSaveFolderCommand.Execute(null);

        Assert.True(Directory.Exists(_data.SavesFolder));
        Assert.Equal([Path.GetFullPath(_data.SavesFolder)], opened);
    }

    [Fact]
    public void A_save_folder_that_cannot_be_created_is_not_opened()
    {
        _folder.Write("saves", "a file where the folder goes");
        var opened = new List<string>();
        var shell = new ShellViewModel(_localizer, quit: () => { }, data: _data, openFolder: opened.Add);

        Menu(shell).OpenSaveFolderCommand.Execute(null);

        Assert.Empty(opened);
    }

    [Fact]
    public void The_save_folder_cannot_be_opened_without_a_data_folder_or_a_way_to_open_it()
    {
        var withoutData = new ShellViewModel(_localizer, quit: () => { }, openFolder: _ => { });
        var withoutAction = new ShellViewModel(_localizer, quit: () => { }, data: _data);

        Assert.False(Menu(withoutData).CanOpenSaveFolder);
        Assert.False(Menu(withoutAction).CanOpenSaveFolder);
    }

    [Fact]
    public void With_no_career_saved_the_menu_lists_none_and_cannot_continue()
    {
        var (_, shell) = Start();

        Assert.Empty(Menu(shell).Careers);
        Assert.False(Menu(shell).HasCareers);
        Assert.False(Menu(shell).ContinueCommand.CanExecute(null));
    }

    [Fact]
    public void Continue_opens_the_most_recently_saved_career_with_its_workbench_switched_off()
    {
        PlayAndQuit();
        PlayAndQuit(career => career.Workbench.DropPart(Breadboard.Data.Id, new Modding.PaintPoint(0, 3000)));
        _folder.Write("saves/career-9/career.json", """{ "schemaVersion": 42 }""");

        var (channels, shell) = Start();
        var menu = Menu(shell);
        Assert.Equal(["career-2", "career-1", "career-9"], menu.Careers.Select(career => career.Id));
        Assert.StartsWith("career-2, saved ", menu.Careers[0].Text.Text);
        Assert.Equal("career-9: saved by a newer version of the game", menu.Careers[2].Text.Text);
        Assert.False(menu.Careers[2].OpenCommand.CanExecute(null));

        menu.ContinueCommand.Execute(null);
        Frames(shell);

        Assert.Equal(new OpenCareer(1, "career-2"), Assert.Single(channels.Sent));
        var career = Career(shell);
        Assert.Equal(2, career.Workbench.Layout.Parts.Count);
        Assert.False(career.IsPowered);
        Assert.DoesNotContain(career.Workbench.Inventory.Items, item => item.PartId == Breadboard.Data.Id);
    }

    [Fact]
    public void A_career_the_logic_thread_refuses_brings_the_menu_back_saying_why()
    {
        PlayAndQuit();
        var registry = new Game.PartRegistry();
        registry.Register(TestParts.Chip);

        var (_, shell) = Start(registry);
        Menu(shell).Careers[0].OpenCommand.Execute(null);
        Frames(shell);

        var menu = Menu(shell);
        Assert.True(menu.IsRefused);
        Assert.Equal("The career holds core.breadboard, which no mod loaded provides.", menu.Refusal?.Text);
        Assert.Single(menu.Careers);
    }

    [Fact]
    public void The_drawers_come_back_as_the_player_left_them()
    {
        PlayAndQuit(career =>
        {
            career.Drawers.MovePanel(CorePanels.Instruction, DrawerSide.Left);
            career.Drawers.Right.Resize(500);
            career.Drawers.Bottom.IsOpen = false;
        });

        var (_, shell) = Start();
        Menu(shell).ContinueCommand.Execute(null);
        Frames(shell);

        var drawers = Career(shell).Drawers;
        Assert.Equal([CorePanels.Inventory, CorePanels.Shop, CorePanels.Instruction], drawers.Left.Tabs.Select(tab => tab.Id));
        Assert.Equal(CorePanels.Instruction, drawers.Left.ActiveTab?.Id);
        Assert.Equal([CorePanels.TechTree, CorePanels.Calculator, CorePanels.Datasheet, CorePanels.OpcodeSheet], drawers.Right.Tabs.Select(tab => tab.Id));
        Assert.Equal(500, drawers.Right.Size);
        Assert.False(drawers.Bottom.IsOpen);
        Assert.Same(Career(shell).Workbench.Inventory, drawers.Left.Tabs[0].Content);
    }

    [Fact]
    public void A_panel_id_the_game_no_longer_knows_disappears_when_the_career_comes_back()
    {
        PlayAndQuit(career => career.Drawers.MovePanel(CorePanels.Shop, DrawerSide.Top));
        var file = _data.CareerFile("career-1");
        File.WriteAllText(file, File.ReadAllText(file).Replace("\"core.face.arduino-mega\"", "\"some-mod.retired\", \"core.face.arduino-mega\"", StringComparison.Ordinal));

        var (channels, shell) = Start();
        Menu(shell).ContinueCommand.Execute(null);
        Frames(shell);
        var drawers = Career(shell).Drawers;

        Assert.Equal([CorePanels.ControlPanel, CorePanels.Shop], drawers.Top.Tabs.Select(tab => tab.Id));
        Assert.DoesNotContain(drawers.ToLayout().Drawers, drawer => drawer.Groups[0].Panels.Contains("some-mod.retired"));
        drawers.Top.IsOpen = false;
        Frames(shell);
        channels.Quit();
        Assert.DoesNotContain("some-mod.retired", File.ReadAllText(file));
    }

    [Fact]
    public void A_drawer_resized_step_by_step_sends_its_layout_once_a_frame()
    {
        var (channels, shell) = Start();
        Menu(shell).NewCareerCommand.Execute(null);
        Frames(shell);
        var drawers = Career(shell).Drawers;

        for (var size = 300; size < 400; size += 10)
            drawers.Left.Resize(size);
        Frames(shell, 2);

        var sent = Assert.Single(channels.Sent.OfType<SetDrawerLayout>());
        Assert.Equal(390, sent.Layout.Drawers.Single(drawer => drawer.Side == DrawerSide.Left).Size);
    }

    [Fact]
    public void Going_back_to_the_main_menu_sends_the_layout_not_yet_sent()
    {
        var (channels, shell) = Start();
        Menu(shell).NewCareerCommand.Execute(null);
        Frames(shell);
        Career(shell).Drawers.Left.IsOpen = false;

        Career(shell).MainMenuCommand.Execute(null);

        Assert.False(Assert.Single(channels.Sent.OfType<SetDrawerLayout>()).Layout.Drawers.Single(drawer => drawer.Side == DrawerSide.Left).IsOpen);
        Assert.IsType<MainMenuViewModel>(shell.CurrentScreen);
    }
}
