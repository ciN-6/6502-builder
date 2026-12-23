using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Presentation.Panels;
using RetroComputer.Modding;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Explanations;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>A long line of an explanation wraps in the panel instead of making it wider than its drawer.</summary>
public sealed class LongLineViewTests : IDisposable
{
    private static readonly string Long = string.Join(' ', Enumerable.Repeat("wordy", 120));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly LogicThread _logic = CurrentApp.StartLogicThread();
    private readonly MainWindow _window;

    public LongLineViewTests()
    {
        var test = Path.Combine(_folder, "test");
        Directory.CreateDirectory(Path.Combine(test, "lang", "en", "techs"));
        File.WriteAllText(Path.Combine(test, "lang", "en", "techs", "core.hard-wired-nop.md"), "# Long\n\n" + Long + "\n");
        var manifest = new ModManifest("test", new Version(1, 0, 0), ContractVersion.Current, ["core"], null, test);
        var explanations = TechExplanations.Load(CurrentApp.Mods with { Mods = [.. CurrentApp.Mods.Mods, manifest] }, CurrentApp.Localizer);
        var shell = new ShellViewModel(CurrentApp.Localizer, quit: () => { }, _logic, CurrentApp.Mods.Parts, explanations: explanations, datasheets: PartDatasheets.Load(CurrentApp.Mods, CurrentApp.Localizer), techs: CurrentApp.Mods.Techs);
        _window = new MainWindow { DataContext = shell, Width = 1400, Height = 900 };
        _window.Show();
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1)
            && !_window.GetVisualDescendants().OfType<MainMenuView>().Any()
            && Find<ExplanationView>(_window, "Explanation").Blocks.Count > 0);
        Render();
    }

    public void Dispose()
    {
        _window.Close();
        _logic.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void A_long_line_wraps_inside_the_drawer()
    {
        var drawer = Find<DrawerView>(_window, "RightDrawer");
        var paragraph = Find<ExplanationView>(_window, "Explanation").GetVisualDescendants().OfType<ExplanationTextBlock>().First(text => text.PlainText.StartsWith("wordy", StringComparison.Ordinal));

        Assert.True(paragraph.Bounds.Width <= drawer.Bounds.Width, $"The line is {paragraph.Bounds.Width} wide in a drawer of {drawer.Bounds.Width}.");
        Assert.True(paragraph.Bounds.Height > paragraph.FontSize * 3, "The line did not wrap.");
    }
}
