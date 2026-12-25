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
/// The two <em>Hello, world!</em>, on one line and on two, in the career screen, in a window with no display, each on its
/// reference build: the LCD and the potentiometer lie on the workbench, the explanation shows with its listings, and its five
/// hints come one by one after what the judge of its validation saw.
/// </summary>
public sealed class HelloWorldViewTests : IDisposable
{
    private const int Pot = 601;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaTheory]
    [InlineData("hello-one-line", 600, "Scrolling message", "The screen is blank or shows dark rectangles", "The scrolling does not count")]
    [InlineData("hello-two-lines", 700, "Whole message", "The screen is hard to read or blank", "The backlight is dark or burnt out")]
    [InlineData("ram-for-stack", 700, "Subroutines", "Compare what the jsr writes", "The message shows but Subroutines does not move", 2)]
    [InlineData("quiet-power", 700, "Whole message", "The message shows but the block in front of it does not", "The screen does not show what you expect")]
    [InlineData("clean-clock", 700, "Ringing clock", "Both validations read the clock", "The blank screen is normal here", 2)]
    [InlineData("waiting-on-lcd", 700, "Whole message", "The screen is blank", "The first line does not read")]
    [InlineData("message-in-memory", 700, "Whole message", "The message asked for is", "Builder is cut or shifted")]
    [InlineData("subroutines-and-stack", 700, "Stack", "A blank screen is normal here", "The addresses make no sense")]
    public void The_reference_build_opens_with_the_LCD_its_explanation_and_five_hints(
        string careerId, int lcd, string validation, string firstHint, string lastHint, int judges = 1)
    {
        var data = new DataFolder(_folder);
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", careerId);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(careerId, "main"))!);
        File.Copy(Path.Combine(source, "career.json"), data.CareerFile(careerId));
        File.Copy(Path.Combine(source, "workbenches", "main.json"), data.WorkbenchFile(careerId, "main"));
        using var logic = new SteppedLogic(data);
        var window = CurrentApp.CreateMainWindow(logic, data);
        window.Width = 1600;
        window.Height = 1000;
        window.Show();
        Click(window, Find<Button>(window, "ContinueButton"));
        Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
        Until(() => career.Workbench.Layout.Part(lcd) is not null && career.Workbench.Layout.Part(Pot) is not null);

        career.Instruction.Choose("core." + careerId);
        career.Drawers.Right.Resize(560);
        Render();
        var panel = Assert.Single(Find<DrawerView>(window, "RightDrawer").GetVisualDescendants().OfType<InstructionPanelView>());
        Screenshots.Save(window, careerId + ".png");

        var hint = Find<Button>(panel, "HintButton");
        for (var asked = 1; asked <= 6; asked++)
        {
            hint.BringIntoView();
            Render();
            Click(window, hint);
            var expected = asked + judges - 1;
            Until(() => career.Instruction.Hints?.Blocks.Count == expected);
            Render();
        }
        var texts = Find<ExplanationView>(panel, "Hints").Blocks.Select(block => Assert.IsType<ExplanationTextBlock>(block).PlainText).ToList();
        Assert.StartsWith($"The judge of {validation}", texts[0], StringComparison.Ordinal);
        Assert.StartsWith(firstHint, texts[judges], StringComparison.Ordinal);
        Assert.StartsWith(lastHint, texts[judges + 4], StringComparison.Ordinal);
        Assert.Equal("5 / 5", Find<TextBlock>(panel, "PointerCount").Text);
        Find<ScrollViewer>(panel, "Scroller").ScrollToEnd();
        Render();
        Screenshots.Save(window, careerId + "-hints.png");
        window.Close();
    }
}
