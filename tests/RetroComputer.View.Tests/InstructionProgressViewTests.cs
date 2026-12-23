using Avalonia.Controls.Primitives;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Avalonia;
using RetroComputer.View.Look;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Modding;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Screens;
using RetroComputer.Simulation;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The progress of the tech shown, fixed at the top of the Instruction panel: the trial of its validation in cells that
/// fill one per work unit and empty when it breaks, or a continuous bar for a trial too long for them, and its parts to
/// place counted on the main build. The top bar shows no trial.
/// </summary>
public sealed class InstructionProgressViewTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private MainWindow? _window;

    public void Dispose()
    {
        _window?.Close();
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private MainWindow Window => _window!;

    private CareerViewModel Career => Assert.IsType<CareerViewModel>(((ShellViewModel)Window.DataContext!).CurrentScreen);

    private TrialCells Cells => Window.GetVisualDescendants().OfType<TrialCells>().Single();

    /// <summary>A new career on the test's tech, whose explanation is longer than the panel, the ticker on its workbench.</summary>
    /// <param name="trialLength">How many work units make a trial.</param>
    /// <param name="threshold">What the test tech's success condition asks: a value no trial reaches unless given.</param>
    private TickChannels Open(int trialLength, double threshold = 1e18, int copies = 2)
    {
        var channels = new TickChannels(trialLength, threshold, copies);
        var texts = Path.Combine(_folder, "test", "lang", "en", "techs");
        Directory.CreateDirectory(texts);
        File.WriteAllText(Path.Combine(texts, "test.ticks.md"), string.Join("\n\n", Enumerable.Repeat("A paragraph of the explanation.", 80)));
        File.WriteAllText(Path.Combine(texts, "test.reading.md"), "Nothing to build.");
        var manifest = new ModManifest("test", new Version(1, 0, 0), ContractVersion.Current, [], null, Path.Combine(_folder, "test"));
        var mods = CurrentApp.Mods with { Mods = [.. CurrentApp.Mods.Mods, manifest], Parts = channels.Parts, Techs = channels.Techs };
        _window = new MainWindow
        {
            DataContext = new ShellViewModel(
                CurrentApp.Localizer, quit: () => { }, channels, channels.Parts,
                explanations: TechExplanations.Load(mods, CurrentApp.Localizer), techs: channels.Techs),
        };
        _window.Show();
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1)
            && !_window.GetVisualDescendants().OfType<MainMenuView>().Any()
            && Career.Workbench.Layout.Parts.Count == 1);
        Render();
        return channels;
    }

    [AvaloniaFact]
    public void The_cells_fill_with_each_work_unit_empty_when_the_trial_breaks_and_stay_in_view_while_the_explanation_scrolls()
    {
        Open(trialLength: 8);
        Assert.Equal((8, 0, false), (Cells.Length, Cells.Progress, Cells.IsContinuous));
        Assert.Contains(Window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "0/8");

        // Every progress the cells take, frame by frame: several frames may pass between two looks.
        var shown = new List<int>();
        Cells.PropertyChanged += (_, e) =>
        {
            if (e.Property == TrialCells.ProgressProperty)
                shown.Add(e.GetNewValue<int>());
        };
        Click(Window, Find<ToggleButton>(Window, "PowerSwitch"));
        Until(() => shown.Count > 11, seconds: 20);

        // A work unit a millisecond: the eighth completes the trial, and the judge breaks the next one after three.
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 0, 1, 2, 3, 0], shown.Take(12));

        // The explanation scrolls under the progress, which does not move.
        var before = Cells.TranslatePoint(default, Window);
        var scroller = Find<ScrollViewer>(Window, "Scroller");
        Assert.True(scroller.Extent.Height > scroller.Viewport.Height);
        scroller.Offset = new Vector(0, 400);
        Render();
        Assert.Equal(400, scroller.Offset.Y);
        Assert.Equal(before, Cells.TranslatePoint(default, Window));
        Assert.True(Cells.IsEffectivelyVisible);
        Assert.True(Cells.TranslatePoint(new Point(0, Cells.Bounds.Height), Window)!.Value.Y <= scroller.TranslatePoint(default, Window)!.Value.Y);
        Until(() => Cells.Progress > 0);
        Screenshots.Save(Window, "instruction-progress.png");

        // Switched off: the same cells, empty.
        Click(Window, Find<ToggleButton>(Window, "PowerSwitch"));
        Until(() => Cells.Progress == 0 && !Career.IsPowered);
        Assert.Equal((8, false), (Cells.Length, Cells.IsContinuous));
    }

    [AvaloniaFact]
    public void A_cell_is_drawn_for_each_work_unit_the_full_ones_first()
    {
        Open(trialLength: 8);
        var cells = new TrialCells { Length = 8, Progress = 5, Width = 160 };
        var window = new Window { Width = 160, Height = 40, Background = Brushes.Black, Content = cells };
        window.Show();
        Render();
        Assert.Same(CurrentApp.FindResource("AccentBrush"), cells.Full);
        Assert.Same(CurrentApp.FindResource("SubtleBorderBrush"), cells.Empty);

        Assert.Equal([true, true, true, true, true, false, false, false], Enumerable.Range(0, 8).Select(i => IsFull(window, cells, cells.Cell(i).Center)));

        cells.Progress = 0;
        Render();
        Assert.All(Enumerable.Range(0, 8), i => Assert.False(IsFull(window, cells, cells.Cell(i).Center)));

        // Too long for cells: one bar, filled up to the trial's fraction.
        cells.Length = 1000;
        cells.Progress = 500;
        Render();
        Assert.True(cells.IsContinuous);
        Assert.True(IsFull(window, cells, new Point(2, cells.Bounds.Height / 2)));
        Assert.True(IsFull(window, cells, new Point(75, cells.Bounds.Height / 2)));
        Assert.False(IsFull(window, cells, new Point(85, cells.Bounds.Height / 2)));
        window.Close();
    }

    [AvaloniaFact]
    public void A_long_trial_shows_a_continuous_bar_in_place_of_the_cells()
    {
        Open(trialLength: 1000);

        Assert.True(Cells.IsContinuous);
        Click(Window, Find<ToggleButton>(Window, "PowerSwitch"));
        Until(() => Cells.Progress > 3, seconds: 10);
        Assert.Equal(1000, Cells.Length);
    }

    [AvaloniaFact]
    public void The_parts_to_place_count_those_on_the_main_build_and_the_section_goes_with_a_tech_that_has_none()
    {
        Open(trialLength: 8);
        var ticker = Assert.Single(Career.Instruction.PartsToPlace);
        Assert.Equal((1, 2, false), (ticker.Placed, ticker.Expected, ticker.IsComplete));
        var line = PartLine();
        Assert.DoesNotContain("complete", line.Classes);
        Assert.Contains(line.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "1/2");

        Career.Workbench.DropPart(TickChannels.Ticker.Id, new PaintPoint(1500, 1500));
        Until(() => ticker.Placed == 2);
        Render();
        Assert.Contains("complete", line.Classes);
        Assert.Contains(line.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "2/2");

        // Clicked on the workbench and deleted, it goes back to the inventory and the count goes down.
        var dropped = Career.Workbench.Layout.Parts.MaxBy(part => part.Part.Part.Id)!;
        var (x, y) = Career.Workbench.ToViewport(dropped.Bounds.Centre);
        Click(Window, Find<Panel>(Window, "Viewport").TranslatePoint(new Point(x, y), Window)!.Value);
        Window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
        Until(() => ticker.Placed == 1);
        Render();
        Assert.Single(Career.Workbench.Layout.Parts);
        Assert.DoesNotContain("complete", line.Classes);
        Assert.Contains(line.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "1/2");

        Assert.True(Find<Border>(Window, "Progress").IsVisible);
        Career.Instruction.Choose("test.reading");
        Render();
        Assert.False(Find<Border>(Window, "Progress").IsVisible);
    }

    [AvaloniaFact]
    public void The_top_bar_shows_no_trial()
    {
        Open(trialLength: 8);

        var career = Window.GetVisualDescendants().OfType<CareerView>().Single();
        Assert.DoesNotContain(career.GetVisualDescendants().OfType<ProgressBar>(), bar => bar.FindAncestorOfType<DrawerView>() is null);
        var counts = career.GetVisualDescendants().OfType<TextBlock>().Where(text => text.Text == "0/8").ToList();
        Assert.All(counts, text => Assert.NotNull(text.FindAncestorOfType<InstructionPanelView>()));
        Assert.Single(counts);
    }

    [AvaloniaFact]
    public void A_succeeded_validation_and_its_tech_show_their_marks_in_the_progress_the_list_and_the_Tech_tree()
    {
        Open(trialLength: 8, threshold: 0);
        var line = TrialLine();
        Assert.False(Mark(line).IsEffectivelyVisible);
        Assert.DoesNotContain(line.GetVisualDescendants().OfType<TextBlock>(), text => text.Classes.Contains("record") && text.IsEffectivelyVisible);

        // The eighth millisecond completes the first trial: its record marks the validation and the tech, and says so.
        Click(Window, Find<ToggleButton>(Window, "PowerSwitch"));
        Until(() => Career.Instruction.Trials[0].IsMet, seconds: 20);
        Until(() => Career.Announcement.IsShown);
        Render();
        Assert.StartsWith("Tech succeeded: ", Career.Announcement.Text?.Text, StringComparison.Ordinal);
        Assert.True(Mark(line).IsEffectivelyVisible);
        var record = Assert.Single(line.GetVisualDescendants().OfType<TextBlock>(), text => text.Classes.Contains("record"));
        Assert.True(record.IsEffectivelyVisible);
        Assert.EndsWith(" work units per second", record.Text, StringComparison.Ordinal);
        // No trial any more beside the mark: the condition is met for good, and the judge has left the build.
        Assert.False(Cells.IsEffectivelyVisible);
        Screenshots.Save(Window, "instruction-succeeded.png");

        // In the panel's list, the tech with a validation is marked; the one without none is not.
        var list = Find<ComboBox>(Window, "TechChoice");
        Assert.Contains(list.GetVisualDescendants().OfType<Icon>(), text => text.Classes.Contains("succeeded") && text.IsEffectivelyVisible);
        list.IsDropDownOpen = true;
        Render();
        var marks = Enumerable.Range(0, 2).Select(index => list.ContainerFromIndex(index)!.GetVisualDescendants()
            .OfType<Icon>().Single(text => text.Classes.Contains("succeeded")).IsEffectivelyVisible);
        Assert.Equal([true, false], marks);
        list.IsDropDownOpen = false;

        // In the Tech tree too.
        Career.Drawers.OpenPanel(CorePanels.TechTree);
        Until(() => Window.GetVisualDescendants().OfType<TechTreeView>().Any());
        Render();
        var tree = Window.GetVisualDescendants().OfType<TechTreeView>().Single();
        var succeeded = tree.GetVisualDescendants().OfType<Icon>().Where(text => text.Classes.Contains("succeeded"));
        Assert.Equal([true, false], succeeded.Select(text => text.IsEffectivelyVisible));
        Screenshots.Save(Window, "tech-tree-succeeded.png");
    }

    [AvaloniaFact]
    public void The_button_buying_what_is_missing_is_inactive_while_nothing_is_missing()
    {
        // The one on the build and the one left in the inventory are the two the tech asks.
        Open(trialLength: 8);

        var button = Find<Button>(Window, "BuyMissingPartsButton");
        Assert.True(button.IsEffectivelyVisible);
        Assert.False(button.IsEffectivelyEnabled);
    }

    [AvaloniaFact]
    public void The_button_buying_what_is_missing_sends_the_tech_to_the_logic_thread()
    {
        var channels = Open(trialLength: 8, copies: 1);

        var button = Find<Button>(Window, "BuyMissingPartsButton");
        Until(() => button.IsEffectivelyEnabled);
        Click(Window, button);

        Until(() => channels.Sent.OfType<BuyMissingParts>().Any());
        Assert.Equal("test.ticks", channels.Sent.OfType<BuyMissingParts>().Single().TechId);
    }

    [AvaloniaFact]
    public void The_button_is_absent_for_a_tech_with_no_parts_to_place()
    {
        Open(trialLength: 8);
        Career.Instruction.Choose("test.reading");
        Render();

        Assert.False(Find<Button>(Window, "BuyMissingPartsButton").IsEffectivelyVisible);
    }

    private Control TrialLine() =>
        Window.GetVisualDescendants().OfType<Control>().Single(control => control.Classes.Contains("trial"));

    private static Icon Mark(Control line) =>
        line.GetVisualDescendants().OfType<Icon>().Single(text => text.Classes.Contains("mark"));

    private Control PartLine() =>
        Window.GetVisualDescendants().OfType<Control>().Single(control => control.Classes.Contains("part-to-place"));

    /// <summary>Whether the pixel at a point of the cells is drawn in the colour of a full cell.</summary>
    private static bool IsFull(Window window, TrialCells cells, Point at)
    {
        var inWindow = cells.TranslatePoint(at, window)!.Value;
        using var frame = window.CaptureRenderedFrame()!;
        var pixel = new byte[4];
        var pinned = GCHandle.Alloc(pixel, GCHandleType.Pinned);
        try
        {
            frame.CopyPixels(new PixelRect((int)inWindow.X, (int)inWindow.Y, 1, 1), pinned.AddrOfPinnedObject(), 4, 4);
        }
        finally
        {
            pinned.Free();
        }
        // The accent, a light yellow, against the dark grey of an empty cell: green is high in either byte order.
        return pixel[1] > 150;
    }

    /// <summary>
    /// A logic loop run by hand, one millisecond of simulated time per snapshot requested, whose validation counts the
    /// ticker's milliseconds, in a trial which the judge breaks at every twelfth millisecond.
    /// </summary>
    private sealed class TickChannels : ILogicChannels
    {
        /// <summary>A module with no pins whose reading counts the milliseconds since its power-on.</summary>
        public static readonly PartData Ticker = new(
            "test.ticker", "test.part.ticker", [new PinData(1, "NC", PinKind.NotConnected)], new ModulePackage(1), new Money(100),
            reading: new ReadingLayout([new("ticks", ReadingFieldKind.Number, 1)]));

        private readonly HandClock _clock = new();
        private readonly LogicLoop _loop;
        private bool _requested;

        public TickChannels(int trialLength, double threshold, int copies = 2)
        {
            Parts = TestParts.Registry();
            Parts.Register(Ticker, () => new TickerChip());
            Techs = new TechTree(
                [
                    new TechData("test.ticks", "test.tech.ticks", [], successConditions: [new SuccessCondition("test.ticks", "work-units-per-second", threshold)], partsToPlace: [new(Ticker.Id, 2)]),
                    new TechData("test.reading", "test.tech.reading", []),
                ],
                Parts, [new Ticks(trialLength)]);
            _loop = new LogicLoop(Parts, career: null, _clock, () => 1, Techs, () =>
            {
                var career = TestParts.Career();
                if (copies > 0) career.Inventory.Add(Ticker.Id, copies);
                return career;
            });
        }

        public PartRegistry Parts { get; }

        public List<Command> Sent { get; } = [];

        public TechTree Techs { get; }

        /// <summary>Passes the command on; a new career comes with the ticker lying on its workbench, under the same number.</summary>
        public void Send(Command command)
        {
            Sent.Add(command);
            _loop.Send(command);
            if (command is NewCareer)
                _loop.Send(new PlacePart(command.Id, 1, Ticker.Id, null, new WorkbenchPoint(500, 500)));
        }

        public void RequestSnapshot()
        {
            _requested = true;
            _loop.RequestSnapshot();
        }

        /// <summary>
        /// Advances only for a snapshot the view asked for, so however often a frame polls, each frame sees the next
        /// millisecond and none is skipped between two frames.
        /// </summary>
        public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot)
        {
            if (!_requested)
            {
                snapshot = null;
                return false;
            }

            _requested = false;
            _clock.Advance(TimeSpan.FromMilliseconds(1));
            _loop.RunSlice();
            return _loop.TryTakeSnapshot(out snapshot);
        }

        public bool TryTakeEvent([NotNullWhen(true)] out GameEvent? gameEvent) => _loop.TryTakeEvent(out gameEvent);
    }

    private sealed class TickerChip : IChip
    {
        public void OnPowerOn(IChipContext context) => context.Schedule(1_000_000, 0);

        public void OnInputsChanged(IChipContext context) { }

        public void OnScheduledEvent(IChipContext context, int eventId)
        {
            context.Reading[0]++;
            context.Schedule(1_000_000, 0);
        }
    }

    private sealed class Ticks(int length) : IValidation
    {
        public string Id => "test.ticks";

        public string InterfacePart => TickChannels.Ticker.Id;

        public int TrialLength => length;

        public IReadOnlyList<Metric> Metrics { get; } = [Metric.WorkUnitsPerSecond];

        public IJudge CreateJudge() => new Judge();

        private sealed class Judge : IJudge
        {
            private double _seen;

            public void Begin(IJudgeContext context) => _seen = context.Reading[0];

            public void Observe(IJudgeContext context)
            {
                var ticks = context.Reading[0];
                if (ticks == _seen) return;
                _seen = ticks;
                if (ticks % 12 == 0)
                {
                    context.Break(new Gap("test.gap", 0, (long)ticks));
                    return;
                }
                context.StartTrial();
                context.WorkUnit();
            }
        }
    }

    private sealed class HandClock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance(TimeSpan time) => _ticks += time.Ticks;
    }
}
