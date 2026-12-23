using RetroComputer.Game.Persistence;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Look;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.Presentation.Tests;

/// <summary>The main menu's three pages: which rows each shows, where the arrow is, and what a row does.</summary>
public sealed class MainMenuPagesTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly Localizer _localizer = new();

    public MainMenuPagesTests()
    {
        _localizer.AddTable("en", """
            {
              "core.ui.menu.career": "{career}, saved {saved}",
              "core.ui.menu.career-newer": "{career}: saved by a newer version of the game",
              "core.ui.menu.career-unreadable": "{career}: cannot be read"
            }
            """);
    }

    public void Dispose() => _folder.Dispose();

    private static SavedCareer Career(string id, SavedCareerStatus status = SavedCareerStatus.Ready) =>
        new(id, DateTimeOffset.UnixEpoch, status);

    private MainMenuViewModel Menu(
        IReadOnlyList<SavedCareer>? careers = null, Action? quit = null, Action? newCareer = null, Action? openFolder = null,
        Action<string>? open = null, PaletteSetting? palette = null, DisplaySetting? display = null) =>
        new(newCareer ?? (() => { }), quit ?? (() => { }), _localizer, careers ?? [], open, openSaveFolder: openFolder,
            palette: palette ?? new PaletteSetting(), display: display ?? new DisplaySetting());

    private static string[] Ids(MainMenuViewModel menu) => [.. menu.Rows.Select(row => row.Id)];

    [Fact]
    public void Without_a_career_the_menu_has_no_Continue_and_the_arrow_is_before_the_first_row()
    {
        var menu = Menu();

        Assert.Equal(MenuPage.Main, menu.Page);
        Assert.Equal(["new-career", "careers", "options", "quit"], Ids(menu));
        Assert.True(menu.Rows[0].IsSelected);
        Assert.Single(menu.Rows, row => row.IsSelected);
    }

    [Fact]
    public void With_a_career_the_menu_starts_on_Continue()
    {
        var menu = Menu([Career("career-1")]);

        Assert.Equal(["continue", "new-career", "careers", "options", "quit"], Ids(menu));
        Assert.True(menu.Rows[0].IsSelected);
    }

    [Fact]
    public void The_arrow_moves_down_and_up_and_stops_at_the_ends()
    {
        var menu = Menu();

        menu.MoveSelection(-1);
        Assert.True(menu.Rows[0].IsSelected);
        menu.MoveSelection(1);
        menu.MoveSelection(1);
        Assert.Equal("options", menu.SelectedRow.Id);
        for (var i = 0; i < 5; i++)
            menu.MoveSelection(1);
        Assert.Equal("quit", menu.SelectedRow.Id);
        Assert.Single(menu.Rows, row => row.IsSelected);
    }

    [Fact]
    public void Activating_the_selected_row_does_what_the_row_says()
    {
        var calls = new List<string>();
        var menu = Menu(newCareer: () => calls.Add("new"), quit: () => calls.Add("quit"));

        menu.ActivateSelected();
        menu.MoveSelection(3);
        menu.ActivateSelected();

        Assert.Equal(["new", "quit"], calls);
    }

    [Fact]
    public void Careers_and_Options_are_pages_and_Escape_goes_back_to_the_menu_with_the_arrow_on_the_row_that_opened_it()
    {
        var menu = Menu(openFolder: () => { });
        menu.MoveSelection(1);
        menu.ActivateSelected();

        Assert.Equal(MenuPage.Careers, menu.Page);
        Assert.Equal(["open-folder", "back"], Ids(menu).Where(id => !id.StartsWith("career:")));

        menu.Back();
        Assert.Equal(MenuPage.Main, menu.Page);
        Assert.Equal("careers", menu.SelectedRow.Id);

        menu.MoveSelection(1);
        menu.ActivateSelected();
        Assert.Equal(MenuPage.Options, menu.Page);
        Assert.Equal(["palette", "display", "back"], Ids(menu));
        menu.Back();
        Assert.Equal("options", menu.SelectedRow.Id);

        menu.Back();
        Assert.Equal(MenuPage.Main, menu.Page);
    }

    [Fact]
    public void The_Back_row_goes_back()
    {
        var menu = Menu();
        menu.OpenPage(MenuPage.Options);
        menu.Select(menu.Rows.Single(row => row.Id == "back"));

        menu.ActivateSelected();

        Assert.Equal(MenuPage.Main, menu.Page);
    }

    [Fact]
    public void The_Careers_page_lists_the_careers_then_Open_folder_and_Back()
    {
        var opened = new List<string>();
        var folder = 0;
        var menu = Menu([Career("career-2"), Career("career-1")], open: opened.Add, openFolder: () => folder++);
        menu.OpenPage(MenuPage.Careers);

        Assert.Equal(["career:career-2", "career:career-1", "open-folder", "back"], Ids(menu));
        Assert.Equal(["career:career-2", "career:career-1"], menu.ListRows.Select(row => row.Id));
        Assert.Equal(["open-folder", "back"], menu.ActionRows.Select(row => row.Id));
        Assert.StartsWith("career-2, saved ", menu.Rows[0].Label.Text);

        menu.ActivateSelected();
        Assert.Equal(["career-2"], opened);

        menu.Select(menu.Rows.Single(row => row.Id == "open-folder"));
        menu.ActivateSelected();
        Assert.Equal(1, folder);
    }

    [Fact]
    public void A_career_that_cannot_be_opened_is_disabled_with_its_reason_and_the_arrow_skips_it()
    {
        var opened = new List<string>();
        var menu = Menu([Career("career-1"), Career("career-9", SavedCareerStatus.Newer)], open: opened.Add, openFolder: () => { });
        menu.OpenPage(MenuPage.Careers);
        var newer = menu.Rows.Single(row => row.Id == "career:career-9");

        Assert.False(newer.IsEnabled);
        Assert.Equal("career-9: saved by a newer version of the game", newer.Label.Text);
        menu.Select(newer);
        Assert.False(newer.IsSelected);
        menu.MoveSelection(1);
        Assert.Equal("open-folder", menu.SelectedRow.Id);
        Assert.Empty(opened);
    }

    [Fact]
    public void Without_a_way_to_open_the_folder_the_Careers_page_does_not_offer_it()
    {
        var menu = Menu([Career("career-1")]);
        menu.OpenPage(MenuPage.Careers);

        Assert.DoesNotContain("open-folder", Ids(menu));
    }

    [Fact]
    public void A_refusal_is_kept_for_the_menu_to_say()
    {
        var menu = new MainMenuViewModel(() => { }, () => { }, _localizer, [], refusal: new Message("core.ui.menu.career-unreadable", MessageArgument.Raw("career", "x")));

        Assert.True(menu.IsRefused);
        Assert.Equal("x: cannot be read", menu.Refusal?.Text);
    }

    [Fact]
    public void Palette_goes_to_the_next_value_at_once_and_tells_which_one_it_shows()
    {
        var palette = new PaletteSetting();
        var menu = Menu(palette: palette);
        menu.OpenPage(MenuPage.Options);
        var row = menu.Rows[0];

        Assert.Equal("atelier", row.PaletteId);
        Assert.Equal("core.ui.palette.atelier", row.Value?.Message.Key);

        menu.Select(row);
        menu.ActivateSelected();

        Assert.Equal("c64", palette.Current.Id);
        Assert.Equal("c64", row.PaletteId);
        Assert.Equal("core.ui.palette.c64", row.Value?.Message.Key);
        Assert.Equal(MenuPage.Options, menu.Page);
    }

    [Fact]
    public void Display_goes_from_the_window_to_full_screen_and_back()
    {
        var display = new DisplaySetting();
        var menu = Menu(display: display);
        menu.OpenPage(MenuPage.Options);
        var row = menu.Rows.Single(r => r.Id == "display");

        Assert.Equal("core.ui.display.window", row.Value?.Message.Key);
        menu.Select(row);
        menu.ActivateSelected();
        Assert.True(display.Current.IsFullScreen);
        Assert.Equal("core.ui.display.fullscreen", row.Value?.Message.Key);
        menu.ActivateSelected();
        Assert.False(display.Current.IsFullScreen);
    }

    [Theory]
    [InlineData(null, "window")]
    [InlineData("", "window")]
    [InlineData("mod.wide", "window")]
    [InlineData("fullscreen", "fullscreen")]
    public void An_absent_or_unknown_display_is_the_window(string? saved, string shown) =>
        Assert.Equal(shown, new DisplaySetting(saved).Current.Id);

    [Fact]
    public void The_shell_saves_the_display_without_touching_the_rest_and_reads_it_back()
    {
        var data = new DataFolder(_folder.Path);
        data.SaveSettings(new GameSettings("fr", 5, new Dictionary<string, int> { ["core.inventory"] = 150 }, "amber"));
        var shell = new ShellViewModel(_localizer, () => { }, data: data);
        Assert.Equal("window", shell.Display.Current.Id);

        shell.Display.Next();

        var saved = data.LoadSettings();
        Assert.Equal("fullscreen", saved.Display);
        Assert.Equal("amber", saved.Palette);
        Assert.Equal(150, saved.PanelZooms["core.inventory"]);
        Assert.Equal("fullscreen", new ShellViewModel(_localizer, () => { }, data: data).Display.Current.Id);
    }

    [Fact]
    public void The_shell_menu_offers_the_shells_palette_and_display()
    {
        var shell = new ShellViewModel(_localizer, () => { });
        var menu = Assert.IsType<MainMenuViewModel>(shell.CurrentScreen);
        menu.OpenPage(MenuPage.Options);
        menu.Select(menu.Rows[0]);
        menu.ActivateSelected();

        Assert.Equal("c64", shell.Palette.Current.Id);
    }
}
