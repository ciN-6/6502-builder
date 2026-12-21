using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.View.Explanations;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// Rotation and the 500 Hz grade in the real window, with the core mod and the real logic thread, on the reference
/// build of <em>Assembly</em>: the grade bought in the Shop opens the clock module's knob up to 500 Hz, the three hints
/// of <em>Assembly</em> show, and the build completes a trial of Rotation at 500 Hz.
/// </summary>
public sealed class RotationViewTests : IDisposable
{
    private const string CareerId = "assembly", TechId = "core.assembly";
    private const int Button = 6, Clock = 4;

    private static readonly RecordId RotationRecord = new("core.rotation", "work-units-per-second");

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly Recorder _received = new();

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void A_500_Hz_clock_module_bought_and_swapped_for_the_slow_one_opens_the_knob_three_hints_show_and_the_LEDs_rotate_to_a_record()
    {
        var data = new DataFolder(_folder);
        CopyReference(data);
        using var logic = CurrentApp.StartLogicThread(data);
        var window = CurrentApp.CreateMainWindow(logic, data);
        window.Width = 1600;
        window.Height = 1000;
        window.Show();
        window.FrameLoop.Add(_received);

        Click(window, Find<Button>(window, "ContinueButton"));
        Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
        var workbench = career.Workbench;
        Until(() => workbench.Layout.Part(Clock) is not null);
        var knob = workbench.Layout.Part(Clock)!.Origin + ClockModuleDrawing.KnobBounds.Centre;
        Assert.Equal(4, workbench.Layout.ControlAt(knob)!.Values);

        // The 500 Hz grade, for sale in the Shop since Assembly: a copy bought goes into the Inventory at that grade, and
        // swapped for the slow module on the build, in the same holes, its knob opens its nine positions.
        var left = Find<DrawerView>(window, "LeftDrawer");
        var tab = left.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("tab") && border.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == "Shop"));
        Click(window, tab);
        Until(() => left.GetVisualDescendants().OfType<ShopView>().Any());
        Render();
        var shop = Assert.Single(left.GetVisualDescendants().OfType<ShopView>());
        Border Grade() => shop.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("shop-item")
                && border.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Classes.Contains("name") && text.Text == "Clock module, 500 Hz"));
        Until(() => shop.GetVisualDescendants().OfType<Border>().Count(border => border.Classes.Contains("shop-item")) > 0);
        Click(window, Grade().GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("buy")));
        var fast = new PartAtGrade(ClockModule.Data.Id, ClockModule.Fast);
        Until(() => workbench.Inventory.Items.Any(item => item.Copies == fast));
        Assert.Equal(4, workbench.Layout.ControlAt(knob)!.Values);

        var body = PackageGeometry.Body(ClockModule.Data, PackageGeometry.PinOffsets(ClockModule.Data));
        var middle = workbench.Layout.Part(Clock)!.Origin + body.Centre;
        workbench.RemoveAt(middle);
        Until(() => workbench.Layout.Part(Clock) is null);
        workbench.Inventory.TakeCommand.Execute(workbench.Inventory.Items.Single(item => item.Copies == fast));
        workbench.PlaceInHand(middle);
        Until(() => workbench.Layout.ControlAt(knob)?.Values == 9);
        Assert.Contains(workbench.Inventory.Items, item => item.Copies == new PartAtGrade(ClockModule.Data.Id, "slow"));
        while (workbench.Layout.ControlAt(knob)!.Value != 8)
        {
            var value = workbench.Layout.ControlAt(knob)!.Value;
            Assert.True(workbench.PressControl(knob));
            Until(() => workbench.Layout.ControlAt(knob)!.Value == value + 1);
        }

        // The three written pointers of Assembly, after what the judge of Rotation saw.
        career.Instruction.Choose(TechId);
        career.Drawers.Right.Resize(560);
        Render();
        var right = Find<DrawerView>(window, "RightDrawer");
        var panel = Assert.Single(right.GetVisualDescendants().OfType<InstructionPanelView>());
        var hint = Find<Button>(panel, "HintButton");
        for (var asked = 1; asked <= 4; asked++)
        {
            hint.BringIntoView();
            Render();
            Click(window, hint);
            var expected = asked;
            Until(() => career.Instruction.Hints?.Blocks.Count == expected);
            Render();
        }
        var texts = Find<ExplanationView>(panel, "Hints").Blocks.Select(block => Assert.IsType<ExplanationTextBlock>(block).PlainText).ToList();
        Assert.Equal(4, texts.Count);
        Assert.StartsWith("The judge of Rotation", texts[0], StringComparison.Ordinal);
        Assert.StartsWith("Indent every instruction", texts[1], StringComparison.Ordinal);
        Assert.StartsWith("The image needs .org $8000 before the code", texts[2], StringComparison.Ordinal);
        Assert.StartsWith("Load $50 into A once", texts[3], StringComparison.Ordinal);
        Assert.Equal("3 / 3", Find<TextBlock>(panel, "PointerCount").Text);

        // Switched on and reset, at 500 Hz: two turns of the LEDs complete a trial and set the record.
        Click(window, Find<ToggleSwitch>(window, "PowerSwitch"));
        Until(() => _received.SimulatedTime > 0);
        var button = workbench.Layout.Part(Button)!;
        Assert.True(workbench.PressControl(button.Origin + PushButtonDrawing.ActuatorBounds.Centre));
        var pressedAt = _received.SimulatedTime;
        Until(() => _received.SimulatedTime > pressedAt + 300_000_000);
        workbench.ReleaseControl();
        Until(() => _received.Record > 0, seconds: 20);

        Find<ScrollViewer>(panel, "Scroller").ScrollToEnd();
        Until(() => !career.Announcement.IsShown && !career.Refusal.IsShown, seconds: 10);
        Render();
        Screenshots.Save(window, "rotation.png");
        window.Close();
    }

    private static void CopyReference(DataFolder data)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", CareerId);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        File.Copy(Path.Combine(source, "career.json"), data.CareerFile(CareerId));
        File.Copy(Path.Combine(source, "workbenches", "main.json"), data.WorkbenchFile(CareerId, "main"));
    }

    /// <summary>What the drawn controls were handed, read during the frame: simulated time and the record of Rotation.</summary>
    private sealed class Recorder : IFrameTarget
    {
        public long SimulatedTime { get; private set; }

        public double Record { get; private set; }

        public void OnSnapshot(Snapshot snapshot)
        {
            SimulatedTime = snapshot.SimulatedTime;
            if (snapshot.Career?.Records is { } records && records.TryGetValue(RotationRecord, out var record))
                Record = record;
        }

        public void Advance(TimeSpan elapsed)
        {
        }
    }
}
