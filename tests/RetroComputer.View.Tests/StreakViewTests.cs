using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Screens;
using RetroComputer.Simulation;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The streak in the top bar, small: it follows the snapshot, growing with each work unit and starting over from zero
/// when the streak completes or breaks, and says nothing else.
/// </summary>
public sealed class StreakViewTests
{
    [AvaloniaFact]
    public void The_streak_in_the_top_bar_follows_the_snapshot_growing_and_starting_over()
    {
        var channels = new TickChannels();
        var window = CurrentApp.CreateMainWindow(channels);
        window.Show();
        Click(window, Find<Button>(window, "NewCareerButton"));
        Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
        Until(() => career.Workbench.Layout.Parts.Count == 1);
        Click(window, Find<ToggleSwitch>(window, "PowerSwitch"));

        var bar = Find<ProgressBar>(window, "StreakBar");
        // Every progress the top bar takes, frame by frame: several frames may pass between two looks below, and a
        // streak shows 0 for one millisecond only.
        var shown = new List<int>();
        career.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CareerViewModel.StreakProgress) && (shown.Count == 0 || shown[^1] != career.StreakProgress))
                shown.Add(career.StreakProgress);
        };
        Until(() =>
        {
            Render();
            if (channels.Last is { Length: > 0 } last && career.StreakProgress == last.Progress)
            {
                Assert.Equal(last.Length, career.StreakLength);
                Assert.Equal((double)last.Progress / last.Length, bar.Value, 9);
                Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == $"{last.Progress}/{last.Length}");
            }
            return shown.Count > 20 && shown.Contains(0);
        }, seconds: 20);

        // The bar shown grew, and started over from zero when a streak completed or broke.
        Assert.Contains(0, shown);
        Assert.Contains(Enumerable.Range(1, shown.Count - 1), i => shown[i] > shown[i - 1]);
        Assert.Contains(Enumerable.Range(1, shown.Count - 1), i => shown[i] < shown[i - 1]);
        Assert.All(shown, progress => Assert.InRange(progress, 0, 7));
        Screenshots.Save(window, "streak-top-bar.png");
        window.Close();
    }

    /// <summary>
    /// A logic loop run by hand, one millisecond of simulated time per snapshot requested, whose validation counts the
    /// ticker's milliseconds: a streak of 8, which the judge breaks at every twelfth millisecond.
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

        public TickChannels()
        {
            var registry = TestParts.Registry();
            registry.Register(Ticker, () => new TickerChip());
            var techs = new TechTree([new TechData("test.ticks", "test.tech.ticks", [], validations: ["test.ticks"])], registry, [new Ticks()]);
            _loop = new LogicLoop(registry, career: null, _clock, () => 1, techs, () =>
            {
                var career = TestParts.Career();
                career.Inventory.Add(Ticker.Id);
                return career;
            });
        }

        /// <summary>The streak of the last snapshot taken.</summary>
        public (int Progress, int Length)? Last { get; private set; }

        /// <summary>Passes the command on; a new career comes with the ticker lying on its workbench, under the same number.</summary>
        public void Send(Command command)
        {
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
            if (!_loop.TryTakeSnapshot(out snapshot)) return false;
            Last = (snapshot.StreakProgress, snapshot.StreakLength);
            return true;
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

    private sealed class Ticks : IValidation
    {
        public string Id => "test.ticks";

        public string InterfacePart => TickChannels.Ticker.Id;

        public int StreakLength => 8;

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
                context.StartStreak();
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
