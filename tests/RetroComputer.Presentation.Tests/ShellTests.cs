using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The shell wired to the logic loop, as the frame loop drives it: New career, events and snapshots handed to
/// the career shown, the top bar's money and power switch.
/// </summary>
public sealed class ShellTests
{
    private readonly LoopChannels _channels = new(TestParts.Registry(), career: null, newCareer: TestParts.Career);
    private readonly ShellViewModel _shell;

    public ShellTests()
    {
        var localizer = new Localizer();
        localizer.AddTable("en", """
            {
              "core.ui.career.money": "{amount}",
              "core.ui.money": "${amount}",
              "core.rejected.not-in-inventory": "No {part} left in the inventory.",
              "test.part.chip": "74HC00"
            }
            """);
        _shell = new ShellViewModel(localizer, quit: () => { }, _channels, TestParts.Registry(), new ManualTime());
    }

    private CareerViewModel Career => Assert.IsType<CareerViewModel>(_shell.CurrentScreen);

    /// <summary>One frame of the frame loop: events, the latest snapshot, the next one asked for.</summary>
    private Snapshot? Frame()
    {
        _shell.TakeEvents();
        _shell.TryTakeSnapshot(out var snapshot);
        _shell.RequestSnapshot();
        return snapshot;
    }

    private void Frames(int count)
    {
        for (var i = 0; i < count; i++)
            Frame();
    }

    private void StartCareer()
    {
        ((MainMenuViewModel)_shell.CurrentScreen).NewCareerCommand.Execute(null);
        Frames(3);
    }

    [Fact]
    public void New_career_starts_one_on_the_logic_thread_and_its_screen_follows_its_snapshots()
    {
        Frames(2);
        StartCareer();

        Assert.IsType<NewCareer>(Assert.Single(_channels.Sent));
        Assert.Equal("$100.00", Career.MoneyText.Text);
        Assert.Contains(Career.Workbench.Inventory.Items, item => item.PartId == Breadboard.Data.Id);
    }

    [Fact]
    public void A_snapshot_published_before_the_career_started_is_not_shown_on_it()
    {
        var loop = new LogicLoop(TestParts.Registry(), career: null, newCareer: TestParts.Career);
        var shell = new ShellViewModel(new Localizer(), quit: () => { }, loop, TestParts.Registry(), new ManualTime());
        shell.RequestSnapshot();
        loop.RunSlice();

        ((MainMenuViewModel)shell.CurrentScreen).NewCareerCommand.Execute(null);

        Assert.False(shell.TryTakeSnapshot(out _));
        Assert.Empty(((CareerViewModel)shell.CurrentScreen).Workbench.Inventory.Items);
        shell.RequestSnapshot();
        loop.RunSlice();
        Assert.True(shell.TryTakeSnapshot(out var shown));
        Assert.Equal(1, shown.LastCommandId);
        Assert.NotEmpty(((CareerViewModel)shell.CurrentScreen).Workbench.Inventory.Items);
    }

    [Fact]
    public void The_power_switch_sends_SetPower_and_shows_what_the_snapshot_says()
    {
        StartCareer();

        Career.IsPowered = true;
        Assert.Equal(new SetPower(2, On: true), _channels.Sent[^1]);
        Frames(3);
        Assert.True(Career.IsPowered);
        Assert.Equal(1ul, Frame()!.Seed);

        Career.IsPowered = false;
        Frames(3);
        Assert.False(Career.IsPowered);
        Assert.Equal(new SetPower(3, On: false), _channels.Sent[^1]);
    }

    [Fact]
    public void A_snapshot_older_than_the_switch_does_not_flip_it_back()
    {
        StartCareer();
        var older = Frame()!;

        Career.IsPowered = true;
        Career.OnSnapshot(older);

        Assert.True(older.LastCommandId < 2);
        Assert.True(Career.IsPowered);
    }

    [Fact]
    public void Replay_the_same_seed_powers_on_again_with_the_seed_of_the_last_run()
    {
        StartCareer();
        Assert.False(Career.ReplaySameSeedCommand.CanExecute(null));

        Career.IsPowered = true;
        Frames(3);
        Career.IsPowered = false;
        Frames(3);
        Assert.True(Career.ReplaySameSeedCommand.CanExecute(null));

        Career.ReplaySameSeedCommand.Execute(null);
        Frames(3);

        Assert.Equal(new SetPower(_channels.Sent[^1].Id, On: true, ReplaySameSeed: true), _channels.Sent[^1]);
        Assert.True(Career.IsPowered);
        Assert.Equal(1ul, Frame()!.Seed);
    }

    [Fact]
    public void Replay_the_same_seed_while_powered_switches_off_then_on_again()
    {
        StartCareer();
        Career.IsPowered = true;
        Frames(3);

        Career.ReplaySameSeedCommand.Execute(null);
        Frames(3);

        Assert.Equal([new SetPower(3, On: false), new SetPower(4, On: true, ReplaySameSeed: true)], _channels.Sent[^2..]);
        Assert.True(Career.IsPowered);
        Assert.Equal(1ul, Frame()!.Seed);
    }

    [Fact]
    public void A_command_refused_on_the_career_is_shown_briefly()
    {
        StartCareer();

        // Three copies: the fourth drop is refused.
        Career.Workbench.DropPart(TestParts.Chip.Id, new PaintPoint(0, 0));
        Career.Workbench.DropPart(TestParts.Chip.Id, new PaintPoint(2000, 0));
        Career.Workbench.DropPart(TestParts.Chip.Id, new PaintPoint(4000, 0));
        Career.Workbench.DropPart(TestParts.Chip.Id, new PaintPoint(6000, 0));
        Frames(3);

        Assert.Equal("No 74HC00 left in the inventory.", Career.Refusal.Text?.Text);
    }

    [Fact]
    public void Going_back_to_the_main_menu_switches_the_workbench_off()
    {
        StartCareer();
        Career.IsPowered = true;
        Frames(3);

        Career.MainMenuCommand.Execute(null);

        Assert.IsType<MainMenuViewModel>(_shell.CurrentScreen);
        Assert.Equal(new SetPower(3, On: false), _channels.Sent[^1]);
    }

    [Fact]
    public void Without_a_logic_thread_the_shell_still_goes_from_screen_to_screen()
    {
        var shell = new ShellViewModel(new Localizer(), quit: () => { });

        ((MainMenuViewModel)shell.CurrentScreen).NewCareerCommand.Execute(null);
        shell.TakeEvents();
        shell.RequestSnapshot();

        Assert.False(shell.TryTakeSnapshot(out _));
        Assert.IsType<CareerViewModel>(shell.CurrentScreen);
    }
}
