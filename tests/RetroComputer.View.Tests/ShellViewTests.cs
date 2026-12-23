using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Templates;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The window, its screens and their static texts, opened with no display.</summary>
public sealed class ShellViewTests
{
    [AvaloniaFact]
    public void Clicking_New_career_shows_the_career_screen()
    {
        var window = OpenMainWindow();
        Screenshots.Save(window, "main-menu.png");

        Click(window, Find<Button>(window, "NewCareerButton"));

        Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1)
            && !window.GetVisualDescendants().OfType<MainMenuView>().Any());
        Screenshots.Save(window, "career.png");
    }

    [AvaloniaFact]
    public void Switching_language_retranslates_a_static_text()
    {
        CurrentApp.Localizer.AddTable("fr", """{ "core.ui.menu.new-career": "Nouvelle carrière" }""");
        var window = OpenMainWindow();
        var newCareer = Find<Button>(window, "NewCareerButton");
        Assert.Contains("New career", Texts(newCareer));

        CurrentApp.Localizer.Language = "fr";
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Nouvelle carrière", Texts(newCareer));
    }

    [AvaloniaFact]
    public void Every_screen_maps_to_its_view_through_an_explicit_data_template()
    {
        var screens = typeof(ScreenViewModel).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(ScreenViewModel)) && !type.IsAbstract);

        var templated = CurrentApp.DataTemplates.OfType<DataTemplate>().Select(template => template.DataType);

        Assert.Empty(screens.Except(templated));
    }

    private static string Texts(Avalonia.Controls.Control root) =>
        string.Join(' ', root.GetVisualDescendants().OfType<Avalonia.Controls.TextBlock>().Select(text => text.Text));
}
