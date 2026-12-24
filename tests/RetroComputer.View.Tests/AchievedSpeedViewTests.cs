using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using RetroComputer.Presentation.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The achieved simulation speed in the real window's top bar, on a PC too slow to keep real time.</summary>
public sealed class AchievedSpeedViewTests : IDisposable
{
    private readonly string _language = CurrentApp.Localizer.Language;
    private readonly SteppedLogic _logic = new();
    private readonly MainWindow _window;

    public AchievedSpeedViewTests()
    {
        _window = CurrentApp.CreateMainWindow(_logic);
        _window.Width = 1400;
        _window.Height = 900;
        _window.Show();
    }

    public void Dispose()
    {
        CurrentApp.Localizer.Language = _language;
        _window.Close();
        _logic.Dispose();
    }

    private CareerViewModel Career => Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);

    /// <summary>Frames on a PC reaching 0.7: each one takes 1/0.7 of the time it simulates.</summary>
    private static void SlowFrames(double seconds)
    {
        var extra = SteppedLogic.FrameTime / 0.7 - SteppedLogic.FrameTime;
        for (var played = TimeSpan.Zero; played < TimeSpan.FromSeconds(seconds); played += SteppedLogic.FrameTime + extra)
        {
            Clock.Advance(extra);
            Frame();
        }
    }

    [AvaloniaFact]
    public void The_top_bar_shows_the_speed_a_slow_pc_reaches_in_both_languages_and_hides_it_once_held()
    {
        CurrentApp.Localizer.Language = "en";
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Until(() => !Career.Announcement.IsShown, seconds: 10);
        Click(_window, Find<ToggleButton>(_window, "PowerSwitch"));
        Settle(3);
        var speed = Find<TextBlock>(_window, "AchievedSpeed");
        Assert.False(speed.IsVisible);

        SlowFrames(5);
        Render();

        Assert.True(speed.IsVisible);
        Assert.Equal("×0.7", speed.Text);
        Assert.StartsWith("This computer cannot keep up", Assert.IsType<string>(ToolTip.GetTip(speed)));
        Screenshots.Save(_window, "418-achieved-speed-en.png");

        CurrentApp.Localizer.Language = "fr";
        Render();
        Assert.Equal("×0,7", speed.Text);
        Assert.StartsWith("Cet ordinateur ne tient pas", Assert.IsType<string>(ToolTip.GetTip(speed)));
        Screenshots.Save(_window, "418-achieved-speed-fr.png");

        Settle(5);
        Render();
        Assert.False(speed.IsVisible);
    }
}
