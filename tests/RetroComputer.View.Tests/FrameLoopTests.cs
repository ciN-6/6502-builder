using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The window's frame loop, against a fake client of the channels run by hand.</summary>
public sealed class FrameLoopTests
{
    private readonly FakeChannels _channels = new(TestParts.Registry(), TestParts.Career);
    private readonly ShellViewModel _shell;
    private readonly MainWindow _window;
    private readonly Target _target = new();

    public FrameLoopTests()
    {
        CurrentApp.Localizer.AddTable("en", TestParts.Names);
        _shell = new ShellViewModel(CurrentApp.Localizer, quit: () => { }, _channels, TestParts.Registry());
        _window = new MainWindow { DataContext = _shell };
        _window.Show();
        _window.FrameLoop.Add(_target);
    }

    private static void Frames(int count)
    {
        for (var i = 0; i < count; i++)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public void Each_frame_hands_the_career_s_snapshot_to_the_shell_and_to_the_drawn_controls_then_asks_for_the_next()
    {
        Frames(3);
        Assert.Equal(0, _target.Snapshots);
        Assert.True(_channels.Requests > 0, "The main menu asks for snapshots too: events still come.");

        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Frames(5);

        var career = Assert.IsType<CareerViewModel>(_shell.CurrentScreen);
        Assert.True(_target.Snapshots > 0);
        Assert.Equal("$ 100.00", career.MoneyText.Text);
        Assert.True(_target.Advanced > TimeSpan.Zero, "Effects move on by the real time elapsed between frames.");
    }

    [AvaloniaFact]
    public void A_minimised_window_asks_for_no_snapshot_and_takes_up_again_once_restored()
    {
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Frames(3);

        _window.WindowState = WindowState.Minimized;
        Frames(1);
        var requests = _channels.Requests;
        var frames = _window.FrameLoop.Frames;
        Frames(5);
        Assert.Equal(requests, _channels.Requests);

        _window.WindowState = WindowState.Normal;
        Frames(3);
        Assert.True(_channels.Requests > requests);
        Assert.True(_window.FrameLoop.Frames > frames);
    }

    /// <summary>A drawn control that counts what the frame loop hands it.</summary>
    private sealed class Target : IFrameTarget
    {
        public int Snapshots { get; private set; }

        public TimeSpan Advanced { get; private set; }

        public void OnSnapshot(Snapshot snapshot) => Snapshots++;

        public void Advance(TimeSpan elapsed) => Advanced += elapsed;
    }
}
