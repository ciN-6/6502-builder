using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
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
/// <em>Bus monitor</em>'s hints and the Tech tree in the real window, with the core mod and the real logic thread: the
/// tutorial's parts placed one after the other unlock <em>Bus monitor</em>, whose Arduino lies loose and unwired on the
/// running workbench, so its NOP validation's judge watches and sees nothing start.
/// </summary>
public sealed class HintsAndTechTreeViewTests : IDisposable
{
    private const string Cpu = "core.w65c02s", Board = "core.breadboard", Clock = "core.clock-module";
    private const string Button = "core.push-button", Arduino = "core.arduino-mega";

    private readonly LogicThread _logic = CurrentApp.StartLogicThread();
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
    public void Asking_for_hints_shows_what_the_judge_saw_then_the_three_pointers_and_the_tree_changes_the_explanation()
    {
        UnlockBusMonitorWithTheArduinoLooseAndPowered();
        Career.Drawers.Right.Resize(560);
        Render();
        var panel = Assert.Single(Right.GetVisualDescendants().OfType<InstructionPanelView>());
        Assert.True(Find<Border>(panel, "HintSection").IsEffectivelyVisible);
        var hints = Find<ExplanationView>(panel, "Hints");
        Assert.Empty(hints.Blocks);

        // The first hint is what the judge saw; each one after it a written pointer, up to the third.
        var hint = Find<Button>(panel, "HintButton");
        for (var asked = 1; asked <= 4; asked++)
        {
            hint.BringIntoView();
            Render();
            Click(_window, hint);
            var expected = asked;
            Until(() => Career.Instruction.Hints?.Blocks.Count == expected);
            Render();
        }

        Assert.Equal(4, hints.Blocks.Count);
        var texts = hints.Blocks.Select(block => Assert.IsType<ExplanationTextBlock>(block).PlainText).ToList();
        Assert.Equal(
            "The judge of NOP has seen no trial start: it is watching the Arduino Mega, and nothing it read starts one yet.",
            texts[0]);
        Assert.StartsWith("The Arduino only reports what is wired to it", texts[1], StringComparison.Ordinal);
        Assert.StartsWith("After a reset the processor reads its reset vector at $FFFC and $FFFD.", texts[2], StringComparison.Ordinal);
        Assert.StartsWith("Tie each data line to +5 V or to ground through a 1 kΩ resistor", texts[3], StringComparison.Ordinal);
        Assert.Contains(Assert.IsType<ExplanationTextBlock>(hints.Blocks[3]).References, reference => reference.Target.Pin == 40);
        Assert.Equal("3 / 3", Find<TextBlock>(panel, "PointerCount").Text);
        Until(() => !Career.Announcement.IsShown && !Career.Refusal.IsShown, seconds: 10);
        Render();
        Find<ScrollViewer>(panel, "Scroller").ScrollToEnd();
        Render();
        Screenshots.Save(_window, "bus-monitor-hints.png");

        // The Tech tree, a click on its tab: every tech, Bus monitor's record of NOP none yet.
        ClickTab("Tech tree");
        Until(() => Right.GetVisualDescendants().OfType<TechTreeView>().Any());
        Render();
        var tree = Assert.Single(Right.GetVisualDescendants().OfType<TechTreeView>());
        Assert.Equal(
            ["The bare processor", "Clock", "Reset", "Bus monitor", "A ROM full of instructions", "Assembly"],
            tree.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("tech-name")).Select(button => button.Content));
        var records = tree.GetVisualDescendants().OfType<TextBlock>().Where(text => text.Classes.Contains("record")).Select(text => text.Text);
        Assert.Equal(["Record of NOP: none yet", "Record of Blink: none yet", "Record of Rotation: none yet"], records);
        var conditions = tree.GetVisualDescendants().OfType<TextBlock>().Where(text => text.Classes.Contains("condition")).Select(text => text.Text);
        Assert.Contains("Place on the main build: Push-button", conditions);
        Screenshots.Save(_window, "tech-tree.png");

        // Choosing Clock in the tree shows its explanation in the Instruction panel, brought back to the front.
        var clock = tree.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, "Clock"));
        Click(_window, clock);
        Until(() => Career.Instruction.TechId == "core.clock" && Right.GetVisualDescendants().OfType<InstructionPanelView>().Any());
        Render();
        panel = Assert.Single(Right.GetVisualDescendants().OfType<InstructionPanelView>());
        var explanation = Find<ExplanationView>(panel, "Explanation");
        Assert.Equal("Clock", Assert.IsType<ExplanationTextBlock>(explanation.Blocks[0]).PlainText);
        Assert.False(Find<Border>(panel, "HintSection").IsVisible);

        // Back to Bus monitor: its hints stayed.
        ClickTab("Tech tree");
        Until(() => Right.GetVisualDescendants().OfType<TechTreeView>().Any());
        Render();
        Click(_window, Right.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, "Bus monitor")));
        Until(() => Career.Instruction.TechId == "core.bus-monitor" && Right.GetVisualDescendants().OfType<InstructionPanelView>().Any());
        Render();
        Assert.Equal(4, Find<ExplanationView>(Assert.Single(Right.GetVisualDescendants().OfType<InstructionPanelView>()), "Hints").Blocks.Count);
    }

    [AvaloniaFact]
    public void The_tab_is_named_Instruction_and_choosing_a_tech_in_it_changes_the_explanation()
    {
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1) && Workbench.Inventory.Items.Count == 4);
        Drop(Board, new PaintPoint(3100, 850));
        Drop(Cpu, Hole("f10") + new PaintPoint(950, -300));
        Until(() => Career.Instruction.Choices.Count == 2 && Career.Announcement.IsShown);
        Render();
        Assert.Equal("core.the-bare-processor", Career.Instruction.TechId);

        // Clock is marked as new in the panel's list and in the Tech tree.
        var list = Find<ComboBox>(_window, "TechChoice");
        list.IsDropDownOpen = true;
        Render();
        var marks = Enumerable.Range(0, 2).Select(index => list.ContainerFromIndex(index)!.GetVisualDescendants()
            .OfType<TextBlock>().Single(text => text.Classes.Contains("new")).IsEffectivelyVisible);
        Assert.Equal([false, true], marks);
        list.IsDropDownOpen = false;
        ClickTab("Tech tree");
        Until(() => Right.GetVisualDescendants().OfType<TechTreeView>().Any());
        Render();
        Screenshots.Save(_window, "tech-tree-new.png");
        Assert.Equal("Clock", Assert.IsType<TechNodeViewModel>(Assert.Single(
            Right.GetVisualDescendants().OfType<TextBlock>(), text => text.Classes.Contains("new") && text.IsEffectivelyVisible).DataContext).Name);

        // A click on the announcement opens its explanation in the Instruction panel, brought to the front, and takes the mark away.
        Click(_window, Find<Button>(_window, "AnnouncementButton"));
        Until(() => Career.Instruction.TechId == "core.clock" && Right.GetVisualDescendants().OfType<InstructionPanelView>().Any());
        Render();
        Assert.False(Career.Announcement.IsShown);
        Assert.Empty(Career.Instruction.NewTechs);

        var titles = Right.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("tab"))
            .SelectMany(border => border.GetVisualDescendants().OfType<TextBlock>()).Select(text => text.Text);
        Assert.Equal(["Instruction", "Tech tree", "Calculator", "Datasheet", "Opcode sheet"], titles);
        var panel = Assert.Single(Right.GetVisualDescendants().OfType<InstructionPanelView>());
        var explanation = Find<ExplanationView>(panel, "Explanation");
        Assert.Equal("Clock", Assert.IsType<ExplanationTextBlock>(explanation.Blocks[0]).PlainText);

        var choice = Find<ComboBox>(panel, "TechChoice");
        Assert.Equal(["The bare processor", "Clock"], choice.Items.Cast<InstructionChoice>().Select(item => item.Name));
        Assert.Equal("Clock", Assert.IsType<InstructionChoice>(choice.SelectedItem).Name);
        choice.SelectedIndex = 0;
        Until(() => Career.Instruction.TechId == "core.the-bare-processor");
        Render();

        Assert.Equal("The bare processor", Assert.IsType<ExplanationTextBlock>(explanation.Blocks[0]).PlainText);
        Until(() => !Career.Announcement.IsShown, seconds: 10);
        Render();
        Screenshots.Save(_window, "instruction-tab.png");
    }

    private void ClickTab(string title)
    {
        var tab = Right.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("tab") && border.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == title));
        Click(_window, tab);
    }

    /// <summary>
    /// Places the breadboard, the processor, the clock module and the push-button, each unlocking the next, then the
    /// Arduino Mega loose above the breadboard, and switches the power on.
    /// </summary>
    private void UnlockBusMonitorWithTheArduinoLooseAndPowered()
    {
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1) && Workbench.Inventory.Items.Count == 4);

        Drop(Board, new PaintPoint(3100, 850));
        Drop(Cpu, Hole("f10") + new PaintPoint(950, -300));
        Until(() => Workbench.Inventory.Items.Any(item => item.PartId == Clock));
        Drop(Clock, Hole("j40") + PackageGeometry.Body(ClockModule.Data, PackageGeometry.PinOffsets(ClockModule.Data)).Centre);
        Until(() => Workbench.Inventory.Items.Any(item => item.PartId == Button));
        Drop(Button, Hole("f6") + PackageGeometry.Body(PushButton.Data, PackageGeometry.PinOffsets(PushButton.Data)).Centre);
        Until(() => Workbench.Inventory.Items.Any(item => item.PartId == Arduino));
        Drop(Arduino, new PaintPoint(3100, -1700));
        Click(_window, Find<ToggleSwitch>(_window, "PowerSwitch"));
        // The seed comes with the first snapshot of the running build, its judges made.
        Until(() => Career.IsPowered && Career.CanReplaySameSeed, seconds: 10);
        Career.Instruction.Choose("core.bus-monitor");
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
