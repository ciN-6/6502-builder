using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The achieved simulation speed in the career's top bar, against a real logic loop run by hand on a clock that makes
/// each slice cost what it would on a slower PC.
/// </summary>
public sealed class AchievedSpeedTests
{
    private const string English = """
        { "core.ui.career.achieved-speed": "×{speed}" }
        """;

    private const string French = """
        { "core.ui.career.achieved-speed": "×{speed}" }
        """;

    private readonly ManualTime _time = new();
    private readonly Localizer _localizer = new();
    private readonly CareerViewModel _career;
    private readonly LoopChannels _channels;

    public AchievedSpeedTests()
    {
        _localizer.AddTable("en", English);
        _localizer.AddTable("fr", French);
        _channels = new LoopChannels(TestParts.Registry(), TestParts.Career(), time: _time);
        _career = new CareerViewModel(_localizer, mainMenu: () => { }, time: _time, channels: _channels, parts: TestParts.Registry());
        _career.IsPowered = true;
    }

    private AchievedSpeedViewModel Speed => _career.AchievedSpeed;

    /// <summary>
    /// Plays <paramref name="seconds"/> of real time on a PC that reaches <paramref name="speed"/>: each slice of
    /// simulated time takes 1/<paramref name="speed"/> as long. Returns whether the speed was shown at any moment.
    /// </summary>
    private bool Run(double speed, double seconds)
    {
        var slice = TimeSpan.FromTicks(LogicLoop.SliceNanoseconds / 100);
        var step = slice / speed;
        var shown = false;
        for (var played = TimeSpan.Zero; played < TimeSpan.FromSeconds(seconds); played += step)
        {
            _time.Advance(step);
            Frame();
            shown |= Speed.IsShown;
        }

        return shown;
    }

    private void Frame()
    {
        _channels.RequestSnapshot();
        if (_channels.TryTakeSnapshot(out var snapshot))
            _career.OnSnapshot(snapshot);
    }

    [Fact]
    public void A_speed_of_0_7_is_shown_in_the_language_of_the_player()
    {
        Run(0.7, seconds: 5);

        Assert.Equal("×0.7", Speed.Text?.Text);
        _localizer.Language = "fr";
        Assert.Equal("×0,7", Speed.Text?.Text);
    }

    [Fact]
    public void Nothing_is_shown_at_the_speed_asked_for()
    {
        Assert.False(Run(1, seconds: 10));
        Assert.Null(Speed.Text);
    }

    [Fact]
    public void Nothing_is_shown_while_the_workbench_is_switched_off()
    {
        Run(0.7, seconds: 5);
        _career.IsPowered = false;
        Frame();

        Assert.False(Speed.IsShown);
        Assert.False(Run(0.7, seconds: 5));
    }

    [Fact]
    public void A_brief_drop_shows_nothing()
    {
        Run(1, seconds: 3);

        Assert.False(Run(0.5, seconds: 1));
        Assert.False(Run(1, seconds: 3));
        Assert.False(Run(0.5, seconds: 1));
        Assert.False(Run(1, seconds: 3));
    }

    [Fact]
    public void It_goes_once_the_speed_asked_for_is_held_again_and_not_at_the_first_good_moment()
    {
        Run(0.7, seconds: 5);

        Run(1, seconds: 1);
        Assert.Equal("×0.7", Speed.Text?.Text);
        Run(0.7, seconds: 1);
        Assert.Equal("×0.7", Speed.Text?.Text);
        Run(1, seconds: 4);
        Assert.False(Speed.IsShown);
    }

    [Fact]
    public void A_time_with_no_snapshot_as_in_a_minimised_window_does_not_count_as_a_slow_time()
    {
        Run(0.5, seconds: 1);
        _time.Advance(TimeSpan.FromMinutes(1));
        Frame();

        Assert.False(Speed.IsShown);
    }
}
