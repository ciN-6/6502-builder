using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;
using Xunit.Sdk;

namespace RetroComputer.View.Tests;

/// <summary>The waiting helper of the view tests: it runs frames of simulated time and never waits on the machine's clock.</summary>
public sealed class UntilTests
{
    [AvaloniaFact]
    public void Until_returns_once_the_condition_holds_having_moved_the_clock_by_the_frames_run()
    {
        var before = Ui.Clock.GetTimestamp();
        var calls = 0;

        Ui.Until(() => ++calls > 3);

        var elapsed = Ui.Clock.GetElapsedTime(before);
        Assert.Equal(3 * SteppedLogic.FrameTime, elapsed);
    }

    [AvaloniaFact]
    public void Until_a_condition_that_holds_at_once_runs_no_frame()
    {
        var before = Ui.Clock.GetTimestamp();

        Ui.Until(() => true);

        Assert.Equal(TimeSpan.Zero, Ui.Clock.GetElapsedTime(before));
    }

    // The timeout is a quarter of the simulated seconds: a wait on the machine's clock would exceed it.
    [AvaloniaFact(Timeout = 30_000)]
    public void Until_fails_after_the_simulated_seconds_given_without_waiting_for_them()
    {
        const double seconds = 120;
        var frames = (int)Math.Ceiling(seconds / SteppedLogic.FrameTime.TotalSeconds);
        var calls = 0;

        var failure = Assert.ThrowsAny<XunitException>(() => Ui.Until(() => { calls++; return false; }, seconds));

        Assert.Contains($"Not reached in {seconds} s of simulated time.", failure.Message);
        Assert.Equal(frames + 1, calls);
    }

    [AvaloniaFact]
    public void Until_moves_a_started_logic_on_and_a_disposed_one_stops()
    {
        var logic = new SteppedLogic();
        var snapshotWhile = () =>
        {
            logic.RequestSnapshot();
            Ui.Frame();
            return logic.TryTakeSnapshot(out _);
        };

        Ui.Until(snapshotWhile);
        logic.Dispose();
        logic.RequestSnapshot();
        Ui.Settle(1);

        Assert.False(logic.TryTakeSnapshot(out _));
    }

    [AvaloniaFact]
    public void Each_frame_runs_the_window_s_frame_loop_even_when_nothing_on_screen_changes()
    {
        var window = Ui.OpenMainWindow();
        Ui.Settle();

        for (var frame = 0; frame < 50; frame++)
        {
            var before = window.FrameLoop.Frames;
            Ui.Frame();
            Assert.True(window.FrameLoop.Frames > before, $"Frame {frame} ran without the frame loop.");
        }

        window.Close();
    }

    [AvaloniaFact]
    public void A_change_of_screen_fades_in_the_same_simulated_time_whatever_the_machine_s_speed()
    {
        var window = Ui.OpenMainWindow();
        Ui.Settle();
        // No click here: the input helpers tick the render timer themselves.
        ((MainMenuViewModel)((ShellViewModel)window.DataContext!).CurrentScreen).NewCareerCommand.Execute(null);
        var before = Ui.Clock.GetTimestamp();

        Ui.Until(() => !window.GetVisualDescendants().OfType<MainMenuView>().Any());

        // The fade starts at the first frame that shows the new screen, and lasts 0.25 s: four frames of 64 ms more.
        Assert.InRange(Ui.Clock.GetElapsedTime(before), 4 * SteppedLogic.FrameTime, 6 * SteppedLogic.FrameTime);
        window.Close();
    }
}
