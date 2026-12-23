using Avalonia.Controls.Primitives;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// Quitting the game and coming back: the real application with the core mod and the real logic thread, saving to a
/// data folder of the test's own.
/// </summary>
public sealed class CareerPersistenceViewTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void Quitting_then_Continue_opens_the_career_again()
    {
        var data = new DataFolder(_folder);

        // A first session: a new career, a breadboard placed, then the game quits.
        using (var logic = CurrentApp.StartLogicThread(data))
        {
            var window = CurrentApp.CreateMainWindow(logic, data);
            window.Show();
            Assert.False(Find<Button>(window, "ContinueButton").IsVisible);
            Click(window, Find<Button>(window, "NewCareerButton"));
            var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
            Buy(career, "core.breadboard");
            career.Workbench.DropPart("core.breadboard", new PaintPoint(3100, 850));
            Until(() => career.Workbench.Layout.Parts.Count == 1);
            window.Close();
        }

        // The next: the menu offers to continue, and the career comes back, switched off.
        using (var logic = CurrentApp.StartLogicThread(data))
        {
            var window = CurrentApp.CreateMainWindow(logic, data);
            window.Show();
            var continueButton = Find<Button>(window, "ContinueButton");
            Assert.True(continueButton.IsVisible);
            Assert.Single(Find<ItemsControl>(window, "Careers").Items);
            Screenshots.Save(window, "main-menu-with-a-career.png");

            Click(window, continueButton);

            Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1)
                && !window.GetVisualDescendants().OfType<MainMenuView>().Any());
            var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
            Until(() => career.Workbench.Layout.Parts.Count == 1);
            Assert.Equal("core.breadboard", career.Workbench.Layout.Parts[0].Part.Part.PartId);
            Assert.DoesNotContain(career.Workbench.Inventory.Items, item => item.PartId == "core.breadboard");
            Assert.Equal("$75.00", Find<TextBlock>(window, "Money").Text);
            Assert.False(career.IsPowered);
            Assert.False(Find<ToggleButton>(window, "PowerSwitch").IsChecked);
            window.Close();
        }
    }
}
