using Avalonia.Controls.Primitives;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.View.Explanations;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// <em>A hard-wired NOP</em>'s hints and the Tech tree in the real window, with the core mod and the real logic thread: its
/// Arduino lies loose and unwired on the running workbench, so its NOP validation's judge watches and sees nothing start.
/// </summary>
public sealed class HintsAndTechTreeViewTests : IDisposable
{
    private const string Cpu = "core.w65c02s", Board = "core.breadboard", Clock = "core.clock-module";
    private const string Button = "core.push-button", Arduino = "core.arduino-mega";

    private readonly SteppedLogic _logic = new SteppedLogic();
    private readonly MainWindow _window;

    public HintsAndTechTreeViewTests()
    {
        _window = CurrentApp.CreateMainWindow(_logic);
        _window.Width = 1600;
        _window.Height = 1000;
        _window.Show();
    }

    public void Dispose()
    {
        _window.Close();
        _logic.Dispose();
    }

    private CareerViewModel Career => Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);

    private WorkbenchViewModel Workbench => Career.Workbench;

    private DrawerView Right => Find<DrawerView>(_window, "RightDrawer");

    [AvaloniaFact]
    public void Asking_for_hints_shows_what_the_judge_saw_then_the_five_pointers_and_the_tree_changes_the_explanation()
    {
        PlaceTheArduinoLooseAndPowered();
        Career.Drawers.Right.Resize(560);
        Render();
        var panel = Assert.Single(Right.GetVisualDescendants().OfType<InstructionPanelView>());
        Assert.True(Find<Border>(panel, "HintSection").IsEffectivelyVisible);
        var hints = Find<ExplanationView>(panel, "Hints");
        Assert.Empty(hints.Blocks);

        // The first hint is what the judge saw; each one after it a written pointer, up to the fifth.
        var hint = Find<Button>(panel, "HintButton");
        for (var asked = 1; asked <= 6; asked++)
        {
            hint.BringIntoView();
            Render();
            Click(_window, hint);
            var expected = asked;
            Until(() => Career.Instruction.Hints?.Blocks.Count == expected);
            Render();
        }

        Assert.Equal(6, hints.Blocks.Count);
        var texts = hints.Blocks.Select(block => Assert.IsType<ExplanationTextBlock>(block).PlainText).ToList();
        Assert.Equal(
            "The judge of NOP has seen no trial start: it is watching the Arduino Mega, and nothing it read starts one yet.",
            texts[0]);
        Assert.StartsWith("The processor runs only if it is powered", texts[1], StringComparison.Ordinal);
        Assert.StartsWith("The processor takes a step on each tick of its clock", texts[2], StringComparison.Ordinal);
        Assert.StartsWith("Left floating, RESB reads noise", texts[3], StringComparison.Ordinal);
        Assert.StartsWith("After a reset the processor reads its reset vector at $FFFC and $FFFD.", texts[4], StringComparison.Ordinal);
        Assert.StartsWith("Tie each data line to +5 V or to ground through a 1 kΩ resistor", texts[5], StringComparison.Ordinal);
        Assert.Contains(Assert.IsType<ExplanationTextBlock>(hints.Blocks[5]).References, reference => reference.Target.Pin == 40);
        Assert.Equal("5 / 5", Find<TextBlock>(panel, "PointerCount").Text);
        Until(() => !Career.Announcement.IsShown && !Career.Refusal.IsShown, seconds: 10);
        Render();
        Find<ScrollViewer>(panel, "Scroller").ScrollToEnd();
        Render();
        Screenshots.Save(_window, "hard-wired-nop-hints.png");

        // The Tech tree, a click on its tab: every tech, the record of NOP none yet.
        ClickTab("Tech tree");
        Until(() => Right.GetVisualDescendants().OfType<TechTreeView>().Any());
        Render();
        var tree = Assert.Single(Right.GetVisualDescendants().OfType<TechTreeView>());
        Assert.Equal(
            ["A hard-wired NOP", "A ROM full of instructions", "Assembly", "Hello, world! on one line", "Hello, world! on two lines", "Subroutines and the stack", "RAM for the stack", "Quiet power", "A clean 1 MHz clock", "Waiting on the LCD", "A message in memory"],
            tree.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("tech-name")).Select(button => button.Content));
        var records = tree.GetVisualDescendants().OfType<TextBlock>().Where(text => text.Classes.Contains("record")).Select(text => text.Text);
        Assert.Equal(["Record of NOP: none yet", "Record of Blink: none yet", "Record of Rotation: none yet", "Record of Scrolling message: none yet", "Record of Whole message: none yet", "Record of Stack: none yet", "Record of Subroutines: none yet", "Record of Whole message: none yet", "Record of Whole message: none yet", "Record of Ringing clock: none yet", "Record of Clean clock: none yet", "Record of Whole message: none yet", "Record of Whole message: none yet"], records);
        Screenshots.Save(_window, "tech-tree.png");

        // Choosing the tech in the tree shows its explanation in the Instruction panel, brought back to the front, its hints kept.
        Click(_window, tree.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, "A hard-wired NOP")));
        Until(() => Career.Instruction.TechId == "core.hard-wired-nop" && Right.GetVisualDescendants().OfType<InstructionPanelView>().Any());
        Render();
        Assert.Equal(6, Find<ExplanationView>(Assert.Single(Right.GetVisualDescendants().OfType<InstructionPanelView>()), "Hints").Blocks.Count);
    }

    [AvaloniaFact]
    public void The_tab_is_named_Instruction_and_choosing_a_tech_in_it_changes_the_explanation()
    {
        // A saved career whose NOP record is set: opening it unlocks A ROM full of instructions, as the first success does.
        var folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var data = new DataFolder(folder);
            SaveCareerWithNopRecord(data);
            using var logic = new SteppedLogic(data);
            var window = CurrentApp.CreateMainWindow(logic, data);
            window.Width = 1600;
            window.Height = 1000;
            window.Show();
            Click(window, Find<Button>(window, "ContinueButton"));
            Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
            var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
            var right = Find<DrawerView>(window, "RightDrawer");
            Until(() => career.Instruction.Choices.Count == 2 && career.Announcement.IsShown);
            Render();
            Assert.Equal("core.hard-wired-nop", career.Instruction.TechId);

            // A ROM full of instructions is marked as new in the panel's list and in the Tech tree.
            var list = Find<ComboBox>(window, "TechChoice");
            list.IsDropDownOpen = true;
            Render();
            var marks = Enumerable.Range(0, 2).Select(index => list.ContainerFromIndex(index)!.GetVisualDescendants()
                .OfType<TextBlock>().Single(text => text.Classes.Contains("new")).IsEffectivelyVisible);
            Assert.Equal([false, true], marks);
            list.IsDropDownOpen = false;
            ClickTab(window, right, "Tech tree");
            Until(() => right.GetVisualDescendants().OfType<TechTreeView>().Any());
            Render();
            Screenshots.Save(window, "tech-tree-new.png");
            Assert.Equal("A ROM full of instructions", Assert.IsType<TechNodeViewModel>(Assert.Single(
                right.GetVisualDescendants().OfType<TextBlock>(), text => text.Classes.Contains("new") && text.IsEffectivelyVisible).DataContext).Name);

            // A click on the announcement opens its explanation in the Instruction panel, brought to the front, and takes the mark away.
            Click(window, Find<Button>(window, "AnnouncementButton"));
            Until(() => career.Instruction.TechId == "core.rom-full-of-instructions" && right.GetVisualDescendants().OfType<InstructionPanelView>().Any());
            Render();
            Assert.False(career.Announcement.IsShown);
            Assert.Empty(career.Instruction.NewTechs);

            var titles = right.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("tab"))
                .SelectMany(border => border.GetVisualDescendants().OfType<TextBlock>()).Select(text => text.Text);
            Assert.Equal(["Instruction", "Tech tree", "Editor", "Calculator", "Opcode sheet"], titles);
            var panel = Assert.Single(right.GetVisualDescendants().OfType<InstructionPanelView>());
            var explanation = Find<ExplanationView>(panel, "Explanation");
            Assert.Equal("A ROM full of instructions", Assert.IsType<ExplanationTextBlock>(explanation.Blocks[0]).PlainText);

            var choice = Find<ComboBox>(panel, "TechChoice");
            Assert.Equal(["A hard-wired NOP", "A ROM full of instructions"], choice.Items.Cast<InstructionChoice>().Select(item => item.Name));
            Assert.Equal("A ROM full of instructions", Assert.IsType<InstructionChoice>(choice.SelectedItem).Name);
            choice.SelectedIndex = 0;
            Until(() => career.Instruction.TechId == "core.hard-wired-nop");
            Render();

            Assert.Equal("A hard-wired NOP", Assert.IsType<ExplanationTextBlock>(explanation.Blocks[0]).PlainText);
            Until(() => !career.Announcement.IsShown, seconds: 10);
            Render();
            Screenshots.Save(window, "instruction-tab.png");
            window.Close();
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>A career whose NOP record is set, as <em>A hard-wired NOP</em> leaves it, before the tech it unlocks has unlocked.</summary>
    private static void SaveCareerWithNopRecord(DataFolder data)
    {
        const string careerId = "instruction";
        var careerFile = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["mode"] = "career",
            ["savedAt"] = "2026-12-15T00:00:00+00:00",
            ["money"] = 8000,
            ["inventory"] = new JsonObject(),
            ["unlockedTechs"] = new JsonArray("core.hard-wired-nop"),
            ["equipmentGrades"] = new JsonObject(),
            ["records"] = new JsonObject
            {
                ["core.hard-wired-nop"] = new JsonObject
                {
                    ["met"] = new JsonObject { ["core.nop"] = new JsonArray("work-units-per-second") },
                    ["values"] = new JsonObject { ["core.nop"] = new JsonObject { ["work-units-per-second"] = 2.5 } },
                },
            },
            ["workbenches"] = new JsonArray("main"),
        };
        var workbench = new JsonObject { ["schemaVersion"] = 1, ["parts"] = new JsonArray(), ["wires"] = new JsonArray(), ["controls"] = new JsonArray() };
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(careerId, "main"))!);
        File.WriteAllText(data.CareerFile(careerId), careerFile.ToJsonString());
        File.WriteAllText(data.WorkbenchFile(careerId, "main"), workbench.ToJsonString());
    }

    private static void ClickTab(Avalonia.Controls.Window window, DrawerView drawer, string title)
    {
        var tab = drawer.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("tab") && border.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == title));
        Click(window, tab);
    }

    private void ClickTab(string title)
    {
        var tab = Right.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("tab") && border.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == title));
        Click(_window, tab);
    }

    /// <summary>
    /// Places the breadboard, the processor, the clock module and the push-button, then the Arduino Mega loose above the
    /// breadboard, and switches the power on.
    /// </summary>
    private void PlaceTheArduinoLooseAndPowered()
    {
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        BuyMainBuild(Career);

        Drop(Board, new PaintPoint(3100, 850));
        Drop(Cpu, Hole("f10") + new PaintPoint(950, -300));
        Buy(Career, Clock);
        Drop(Clock, Hole("j40") + PackageGeometry.Body(ClockModule.Data, PackageGeometry.PinOffsets(ClockModule.Data)).Centre);
        Buy(Career, Button);
        Drop(Button, Hole("f6") + PackageGeometry.Body(PushButton.Data, PackageGeometry.PinOffsets(PushButton.Data)).Centre);
        Buy(Career, Arduino);
        Drop(Arduino, new PaintPoint(3100, -1700));
        Click(_window, Find<ToggleButton>(_window, "PowerSwitch"));
        // The seed comes with the first snapshot of the running build, its judges made.
        Until(() => Career.IsPowered && Career.CanReplaySameSeed, seconds: 10);
    }

    private void Drop(string partId, PaintPoint at)
    {
        Workbench.DropPart(partId, at);
        Until(() => Workbench.Layout.Parts.Any(part => part.Part.Part.PartId == partId));
    }

    private static PaintPoint Hole(string name)
    {
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == name);
        return new PaintPoint(hole.XMils, hole.YMils);
    }
}
