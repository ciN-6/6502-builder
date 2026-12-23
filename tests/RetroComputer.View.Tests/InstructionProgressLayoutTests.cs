using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Avalonia;
using RetroComputer.View.Look;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game.Drawers;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The progress of <em>A ROM full of instructions</em>, the tech with the most parts to place, in drawers too short or
/// too narrow for it: the explanation keeps some height, and the counts stay in view.
/// </summary>
public sealed partial class InstructionProgressLayoutTests : IDisposable
{
    private const string CareerId = "rom", Tech = "core.rom-full-of-instructions";

    /// <summary>French names, as long as French makes them.</summary>
    private const string French = """
        {
          "core.validation.blink": "Clignotement des huit LED",
          "core.part.breadboard": "Plaque d'essai sans soudure", "core.part.at28c256": "EEPROM 28C256 de 32 Kio",
          "core.part.74hc1g00": "Porte NON-ET simple 74HC1G00", "core.part.w65c22": "Adaptateur d'interface polyvalent W65C22",
          "core.part.led": "LED rouge", "core.part.resistor-220": "Résistance de 220 Ω",
          "core.part.programmer": "Programmateur d'EEPROM"
        }
        """;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly LogicThread _logic;
    private readonly MainWindow _window;

    public InstructionProgressLayoutTests()
    {
        var data = new DataFolder(_folder);
        SaveCareer(data);
        _logic = CurrentApp.StartLogicThread(data);
        _window = CurrentApp.CreateMainWindow(_logic, data);
        _window.Show();
        Click(_window, Find<Button>(_window, "ContinueButton"));
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1)
            && !_window.GetVisualDescendants().OfType<MainMenuView>().Any()
            && Career.Workbench.Layout.Parts.Count == 2);
        Career.Instruction.Choose(Tech);
        Assert.Equal(7, Career.Instruction.PartsToPlace.Count);
    }

    public void Dispose()
    {
        _window.Close();
        _logic.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private CareerViewModel Career => Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);

    private Border Progress => Find<Border>(_window, "Progress");

    private void ShowIn(DrawerSide side, double size)
    {
        Career.Drawers.MovePanel(CorePanels.Instruction, side);
        Career.Drawers.OpenPanel(CorePanels.Instruction);
        var drawers = Career.Drawers;
        var drawer = side switch { DrawerSide.Left => drawers.Left, DrawerSide.Right => drawers.Right, DrawerSide.Top => drawers.Top, _ => drawers.Bottom };
        drawer.Resize(size);
        Render();
        Render();
    }

    [AvaloniaTheory]
    [InlineData(DrawerSide.Bottom, 180, 48)]
    [InlineData(DrawerSide.Top, 180, 48)]
    [InlineData(DrawerSide.Bottom, DrawerLayout.MinimumSize, 24)]
    [InlineData(DrawerSide.Top, DrawerLayout.MinimumSize, 24)]
    public void In_a_short_drawer_the_progress_scrolls_by_itself_and_leaves_the_explanation_usable_height(DrawerSide side, double size, double usable)
    {
        ShowIn(side, size);

        var panel = _window.GetVisualDescendants().OfType<InstructionPanelView>().Single();
        var explanation = Find<ScrollViewer>(panel, "Scroller");
        Assert.True(explanation.Viewport.Height >= usable, $"The explanation has {explanation.Viewport.Height}.");
        Assert.True(Within(explanation, panel).Bottom <= panel.Bounds.Height + 0.5);
        Assert.True(Within(Progress, panel).Bottom <= Within(explanation, panel).Top);

        // Every line of the progress can be brought into its own view, at least a line high, with nothing else moving.
        var scroller = Progress.GetVisualDescendants().OfType<ScrollViewer>().Single();
        Assert.True(scroller.Viewport.Height >= 16, $"The progress has {scroller.Viewport.Height}.");
        Assert.True(scroller.Extent.Height > scroller.Viewport.Height);
        var before = Within(Progress, panel);
        foreach (var count in Counts())
        {
            count.BringIntoView();
            Render();
            var seen = Within(count, scroller);
            Assert.True(seen.Top >= -0.5 && seen.Bottom <= scroller.Bounds.Height + 0.5, $"{count.Text} is at {seen} in {scroller.Bounds.Height}.");
        }
        Assert.Equal(before, Within(Progress, panel));
        Assert.Equal(0, explanation.Offset.Y);
    }

    [AvaloniaTheory]
    [InlineData("en", 280)]
    [InlineData("fr", 280)]
    [InlineData("en", 140)]
    [InlineData("fr", 140)]
    [InlineData("en", DrawerLayout.MinimumSize)]
    [InlineData("fr", DrawerLayout.MinimumSize)]
    public void In_a_narrow_drawer_the_counts_and_the_marks_stay_whole_beside_the_longest_names(string language, double size)
    {
        CurrentApp.Localizer.AddTable("fr", French);
        CurrentApp.Localizer.Language = language;
        Dispatcher.UIThread.RunJobs();
        ShowIn(DrawerSide.Left, size);

        // The trial, then the seven parts, the programmer's line complete.
        var counts = Counts();
        Assert.Equal(["0/8", "1/2", "0/1", "0/2", "0/1", "0/8", "0/8", "1/1"], counts.Select(count => count.Text));
        var mark = Progress.GetVisualDescendants().OfType<Icon>().Single(icon => icon.Classes.Contains("mark") && icon.IsVisible);
        var markAt = Within(mark, Progress);
        Assert.True(markAt.Left >= 0 && markAt.Right <= Progress.Bounds.Width, $"The mark is at {markAt} in {Progress.Bounds.Width}.");
        Assert.All(counts, text =>
        {
            var at = Within(text, Progress);
            Assert.True(at.Left >= 0 && at.Right <= Progress.Bounds.Width, $"{text.Text} is at {at} in {Progress.Bounds.Width}.");
            Assert.True(text.Bounds.Width + 0.5 >= text.TextLayout.Width, $"{text.Text} has {text.Bounds.Width} of {text.TextLayout.Width}.");
        });

        // At the width the left drawer starts with, the trial keeps its cells beside the longest name.
        if (size >= 280)
            Assert.False(Progress.GetVisualDescendants().OfType<TrialCells>().Single().IsContinuous);

        // A name ends before its count starts.
        foreach (var count in counts)
        {
            var name = count.GetVisualParent()!.GetVisualChildren().OfType<TextBlock>().Single(text => text.Classes.Contains("name"));
            Assert.True(Within(name, Progress).Right <= Within(count, Progress).Left, $"{name.Text} runs over {count.Text}.");
        }
    }

    private List<TextBlock> Counts() =>
        [.. Progress.GetVisualDescendants().OfType<TextBlock>().Where(text => Count().IsMatch(text.Text ?? ""))];

    private static Rect Within(Visual visual, Visual ancestor) =>
        new Rect(visual.Bounds.Size).TransformToAABB(visual.TransformToVisual(ancestor)!.Value);

    [GeneratedRegex(@"^\d+/\d+$")]
    private static partial Regex Count();

    /// <summary>A career that has unlocked the tech, with a breadboard and the programmer on the workbench.</summary>
    private static void SaveCareer(DataFolder data)
    {
        var career = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["mode"] = "career",
            ["savedAt"] = "2026-12-15T00:00:00+00:00",
            ["money"] = 13000,
            ["inventory"] = new JsonObject(),
            ["unlockedTechs"] = new JsonArray("core.hard-wired-nop", Tech),
            ["equipmentGrades"] = new JsonObject(),
            ["workbenches"] = new JsonArray("main"),
        };
        var workbench = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["parts"] = new JsonArray(Part(1, Breadboard.Data, 0), Part(2, Programmer.Data, 9000)),
            ["wires"] = new JsonArray(),
            ["controls"] = new JsonArray(),
        };
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        File.WriteAllText(data.CareerFile(CareerId), career.ToJsonString());
        File.WriteAllText(data.WorkbenchFile(CareerId, "main"), workbench.ToJsonString());
    }

    private static JsonObject Part(int id, PartData data, int x) =>
        new() { ["id"] = id, ["part"] = data.Id, ["shape"] = ShapeFingerprint.Of(data), ["x"] = x, ["y"] = 0 };
}
