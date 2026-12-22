using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game.Persistence;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Explanations;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// <em>Hello, world! on one line</em> in the career screen, in a window with no display, on the tech's reference build:
/// the LCD and the potentiometer lie on the workbench, the explanation shows with its listings, and its five hints come
/// one by one after what the judge of the Scrolling message saw.
/// </summary>
public sealed class HelloOneLineViewTests : IDisposable
{
    private const string CareerId = "hello-one-line", TechId = "core.hello-one-line";
    private const int Lcd = 600, Pot = 601;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void The_reference_build_opens_with_the_LCD_its_explanation_and_five_hints()
    {
        var data = new DataFolder(_folder);
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", CareerId);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        File.Copy(Path.Combine(source, "career.json"), data.CareerFile(CareerId));
        File.Copy(Path.Combine(source, "workbenches", "main.json"), data.WorkbenchFile(CareerId, "main"));
        using var logic = CurrentApp.StartLogicThread(data);
        var window = CurrentApp.CreateMainWindow(logic, data);
        window.Width = 1600;
        window.Height = 1000;
        window.Show();
        Click(window, Find<Button>(window, "ContinueButton"));
        Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
        Until(() => career.Workbench.Layout.Part(Lcd) is not null && career.Workbench.Layout.Part(Pot) is not null);

        career.Instruction.Choose(TechId);
        career.Drawers.Right.Resize(560);
        Render();
        var panel = Assert.Single(Find<DrawerView>(window, "RightDrawer").GetVisualDescendants().OfType<InstructionPanelView>());
        Screenshots.Save(window, "hello-one-line.png");

        var hint = Find<Button>(panel, "HintButton");
        for (var asked = 1; asked <= 6; asked++)
        {
            hint.BringIntoView();
            Render();
            Click(window, hint);
            var expected = asked;
            Until(() => career.Instruction.Hints?.Blocks.Count == expected);
            Render();
        }
        var texts = Find<ExplanationView>(panel, "Hints").Blocks.Select(block => Assert.IsType<ExplanationTextBlock>(block).PlainText).ToList();
        Assert.StartsWith("The judge of Scrolling message", texts[0], StringComparison.Ordinal);
        Assert.StartsWith("The screen is blank or shows dark rectangles", texts[1], StringComparison.Ordinal);
        Assert.StartsWith("The scrolling does not count", texts[5], StringComparison.Ordinal);
        Assert.Equal("5 / 5", Find<TextBlock>(panel, "PointerCount").Text);
        Find<ScrollViewer>(panel, "Scroller").ScrollToEnd();
        Render();
        Screenshots.Save(window, "hello-one-line-hints.png");
        window.Close();
    }
}
