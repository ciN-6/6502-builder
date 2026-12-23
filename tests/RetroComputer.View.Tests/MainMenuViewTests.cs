using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game.Persistence;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Look;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The main menu's button that opens the save folder, with the opening itself replaced by the test.</summary>
public sealed class MainMenuViewTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void Clicking_Open_save_folder_opens_the_saves_folder()
    {
        var data = new DataFolder(_folder);
        var opened = new List<string>();
        var window = CurrentApp.CreateMainWindow(data: data, openFolder: opened.Add);
        window.Show();
        Render();
        Click(window, Find<Button>(window, "CareersButton"));
        var button = Find<Button>(window, "OpenSaveFolderButton");
        Assert.True(button.IsVisible);
        Assert.Contains("Open save folder", Texts(button));

        Click(window, button);

        Assert.Equal([Path.GetFullPath(data.SavesFolder)], opened);
        window.Close();
    }

    [AvaloniaFact]
    public void Without_a_data_folder_Open_save_folder_is_not_offered()
    {
        var window = OpenMainWindow();
        Click(window, Find<Button>(window, "CareersButton"));

        Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => button.Name == "OpenSaveFolderButton");
        window.Close();
    }

    private static void Press(Window window, Key key, PhysicalKey physical)
    {
        window.KeyPress(key, RawInputModifiers.None, physical, null);
        Dispatcher.UIThread.RunJobs();
    }

    private static MainMenuViewModel Menu(Window window) =>
        Assert.IsType<MainMenuViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);

    private static IEnumerable<Button> Rows(Window window) =>
        window.GetVisualDescendants().OfType<Button>().Where(button => button.DataContext is MenuRowViewModel);

    private static bool HasArrow(Window window, string id) =>
        Rows(window).Single(button => ((MenuRowViewModel)button.DataContext!).Id == id)
            .GetVisualDescendants().OfType<Icon>().Single(icon => icon.Kind == IconKind.Hand).IsEffectivelyVisible;

    [AvaloniaFact]
    public void Without_a_career_there_is_no_Continue_and_the_arrow_is_before_the_first_row()
    {
        var window = OpenMainWindow();

        Assert.Equal(["NewCareerButton", "CareersButton", "OptionsButton", "QuitButton"], Rows(window).Select(button => button.Name));
        Assert.True(HasArrow(window, "new-career"));
        Assert.False(HasArrow(window, "quit"));
        window.Close();
    }

    [AvaloniaFact]
    public void The_menu_and_its_pages_are_walked_with_the_arrows_Enter_and_Escape()
    {
        var window = OpenMainWindow();

        Press(window, Key.Down, PhysicalKey.ArrowDown);
        Assert.True(HasArrow(window, "careers"));
        Press(window, Key.Enter, PhysicalKey.Enter);
        Assert.Equal(MenuPage.Careers, Menu(window).Page);
        Assert.Contains("BackButton", Rows(window).Select(button => button.Name));

        Press(window, Key.Escape, PhysicalKey.Escape);
        Assert.Equal(MenuPage.Main, Menu(window).Page);
        Assert.True(HasArrow(window, "careers"));

        Press(window, Key.Down, PhysicalKey.ArrowDown);
        Press(window, Key.Enter, PhysicalKey.Enter);
        Assert.Equal(MenuPage.Options, Menu(window).Page);
        Press(window, Key.Enter, PhysicalKey.Enter);
        Assert.Equal("c64", ((ShellViewModel)window.DataContext!).Palette.Current.Id);
        Assert.Equal(Avalonia.Media.Color.Parse("#1C1B3A"), CurrentApp.Brushes[PaletteRole.PanelBackground].Color);

        Press(window, Key.Down, PhysicalKey.ArrowDown);
        Press(window, Key.Down, PhysicalKey.ArrowDown);
        Press(window, Key.Enter, PhysicalKey.Enter);
        Assert.Equal(MenuPage.Main, Menu(window).Page);
        CurrentApp.Brushes.Apply(RetroComputer.Presentation.Look.Palettes.Default);
        window.Close();
    }

    [AvaloniaFact]
    public void The_pointer_moves_the_arrow_and_a_click_goes_to_the_page()
    {
        var window = OpenMainWindow();
        var options = Find<Button>(window, "OptionsButton");

        window.MouseMove(Centre(window, options));
        Dispatcher.UIThread.RunJobs();
        Assert.True(HasArrow(window, "options"));
        Assert.False(HasArrow(window, "new-career"));

        Click(window, options);
        Assert.Equal(MenuPage.Options, Menu(window).Page);
        Click(window, Find<Button>(window, "BackButton"));
        Assert.Equal(MenuPage.Main, Menu(window).Page);
        window.Close();
    }

    [AvaloniaFact]
    public void A_click_on_Palette_or_Display_goes_to_the_next_value_at_once_and_it_is_there_at_the_next_launch()
    {
        var data = new DataFolder(_folder);
        var window = CurrentApp.CreateMainWindow(data: data);
        window.Show();
        try
        {
            Click(window, Find<Button>(window, "OptionsButton"));
            var palette = Find<Button>(window, "PaletteButton");
            Assert.Contains("Atelier", Texts(palette));
            Assert.Equal(WindowState.Normal, window.WindowState);

            Click(window, palette);
            Click(window, Find<Button>(window, "DisplayButton"));

            Assert.Contains("C64", Texts(Find<Button>(window, "PaletteButton")));
            Assert.Contains("Full screen", Texts(Find<Button>(window, "DisplayButton")));
            Assert.Equal(Avalonia.Media.Color.Parse("#1C1B3A"), CurrentApp.Brushes[PaletteRole.PanelBackground].Color);
            Assert.Equal(WindowState.FullScreen, window.WindowState);
            window.Close();

            var next = CurrentApp.CreateMainWindow(data: data);
            next.Show();
            Assert.Equal(WindowState.FullScreen, next.WindowState);
            Assert.Equal("c64", ((ShellViewModel)next.DataContext!).Palette.Current.Id);
            Click(next, Find<Button>(next, "OptionsButton"));
            Assert.Contains("C64", Texts(Find<Button>(next, "PaletteButton")));
            next.Close();
        }
        finally
        {
            CurrentApp.Brushes.Apply(RetroComputer.Presentation.Look.Palettes.Default);
        }
    }

    private static string Texts(Control root) =>
        string.Join(' ', root.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text + string.Concat(text.Inlines?.OfType<Avalonia.Controls.Documents.Run>().Select(run => run.Text) ?? [])));

    [AvaloniaFact]
    public void The_Palette_option_shows_four_colours_of_the_palette()
    {
        var window = OpenMainWindow();
        Click(window, Find<Button>(window, "OptionsButton"));

        var swatches = Find<Button>(window, "PaletteButton").GetVisualDescendants().OfType<Border>()
            .Where(border => border.Classes.Contains("swatch")).ToList();

        Assert.Equal(4, swatches.Count);
        Assert.All(swatches, border => Assert.IsAssignableFrom<ISolidColorBrush>(border.Background));
        window.Close();
    }

    private (Window Window, MainMenuViewModel Menu) CareersWindow(int count, bool newer = false)
    {
        var careers = Enumerable.Range(1, count)
            .Select(n => new SavedCareer($"career-{n}", DateTimeOffset.UnixEpoch, newer && n == count ? SavedCareerStatus.Newer : SavedCareerStatus.Ready))
            .ToList();
        var menu = new MainMenuViewModel(() => { }, () => { }, CurrentApp.Localizer, careers, openSaveFolder: () => { });
        var window = new Window { Width = 800, Height = 500, Content = new MainMenuView { DataContext = menu } };
        window.Show();
        Render();
        menu.OpenPage(MenuPage.Careers);
        Render();
        return (window, menu);
    }

    [AvaloniaFact]
    public void A_long_list_of_careers_scrolls_and_nothing_goes_past_800_by_500()
    {
        var (window, _) = CareersWindow(40);

        var scroll = window.GetVisualDescendants().OfType<ScrollViewer>().First();
        Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
        foreach (var name in new[] { "OpenSaveFolderButton", "BackButton" })
        {
            var button = Find<Button>(window, name);
            var bottom = ((Visual)button).TranslatePoint(new Point(0, button.Bounds.Height), window)!.Value.Y;
            Assert.True(bottom <= 500, $"{name} ends at {bottom}");
        }

        window.Close();
    }

    [AvaloniaFact]
    public void Each_page_fits_800_by_500()
    {
        var window = OpenMainWindow();
        window.Width = 800;
        window.Height = 500;
        Render();
        foreach (var name in new[] { "QuitButton" })
        {
            var button = Find<Button>(window, name);
            Assert.True(((Visual)button).TranslatePoint(new Point(0, button.Bounds.Height), window)!.Value.Y <= 500);
        }

        Click(window, Find<Button>(window, "OptionsButton"));
        var back = Find<Button>(window, "BackButton");
        Assert.True(((Visual)back).TranslatePoint(new Point(0, back.Bounds.Height), window)!.Value.Y <= 500);
        window.Close();
    }

    [AvaloniaFact]
    public void A_career_that_cannot_be_opened_is_disabled_and_says_why()
    {
        var (window, menu) = CareersWindow(2, newer: true);

        var row = Rows(window).Single(button => ((MenuRowViewModel)button.DataContext!).Id == "career:career-2");
        Assert.False(row.IsEnabled);
        Assert.Contains("saved by a newer version", Texts(row));
        Assert.True(Rows(window).Single(button => ((MenuRowViewModel)button.DataContext!).Id == "career:career-1").IsEnabled);
        window.Close();
    }

    [AvaloniaFact]
    public void A_refusal_to_open_a_career_has_the_colours_of_trouble_and_the_exclamation_mark()
    {
        var menu = new MainMenuViewModel(
            () => { }, () => { }, CurrentApp.Localizer, [],
            refusal: new Message("core.ui.menu.career-unreadable", MessageArgument.Raw("career", "career-1")));
        var window = new Window { Width = 800, Height = 500, Content = new MainMenuView { DataContext = menu } };
        window.Show();
        Render();

        var refusal = Find<Border>(window, "Refusal");
        Assert.True(refusal.IsVisible);
        Assert.Same(CurrentApp.Brushes[PaletteRole.TroubleBackground], refusal.Background);
        Assert.Same(CurrentApp.Brushes[PaletteRole.TroubleFrame], refusal.BorderBrush);
        Assert.Contains(refusal.GetVisualDescendants().OfType<Icon>(), icon => icon.Kind == IconKind.Alert);
        window.Close();
    }

    [AvaloniaFact]
    public void The_texts_are_in_French_too()
    {
        var window = OpenMainWindow();
        try
        {
            CurrentApp.Localizer.Language = "fr";
            Render();

            Assert.Contains("Nouvelle carrière", Texts(Find<Button>(window, "NewCareerButton")));
            Click(window, Find<Button>(window, "OptionsButton"));
            Assert.Contains("Affichage", Texts(Find<Button>(window, "DisplayButton")));
            Assert.Contains("Fenêtre", Texts(Find<Button>(window, "DisplayButton")));
            Assert.Contains("Retour", Texts(Find<Button>(window, "BackButton")));
        }
        finally
        {
            CurrentApp.Localizer.Language = "en";
            window.Close();
        }
    }
}
