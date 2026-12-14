using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Templates;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;

namespace RetroComputer.View.Tests;

/// <summary>The window, its screens and their static texts, opened with no display.</summary>
public sealed class ShellViewTests
{
    private static App App => (App)Application.Current!;

    private static MainWindow OpenMainWindow()
    {
        var window = App.CreateMainWindow();
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static T Find<T>(Visual root, string name) where T : Control =>
        root.GetVisualDescendants().OfType<T>().SingleOrDefault(control => control.Name == name)
        ?? throw new InvalidOperationException($"No {typeof(T).Name} named {name} on screen.");

    private static void Click(Window window, Control control)
    {
        var centre = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(centre, MouseButton.Left);
        window.MouseUp(centre, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Runs the dispatcher and the render clock until <paramref name="condition"/> holds.</summary>
    private static void Until(Func<bool> condition, double seconds = 5)
    {
        var end = DateTime.UtcNow.AddSeconds(seconds);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "Timed out.");
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(10);
        }
    }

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
        App.Localizer.AddTable("fr", """{ "core.ui.menu.new-career": "Nouvelle carrière" }""");
        var window = OpenMainWindow();
        var newCareer = Find<Button>(window, "NewCareerButton");
        Assert.Equal("New career", newCareer.Content);

        App.Localizer.Language = "fr";
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Nouvelle carrière", newCareer.Content);
    }

    [AvaloniaFact]
    public void Every_screen_maps_to_its_view_through_an_explicit_data_template()
    {
        var screens = typeof(ScreenViewModel).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(ScreenViewModel)) && !type.IsAbstract);

        var templated = App.DataTemplates.OfType<DataTemplate>().Select(template => template.DataType);

        Assert.Empty(screens.Except(templated));
    }
}
