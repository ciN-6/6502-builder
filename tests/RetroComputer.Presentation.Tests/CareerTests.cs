using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Mods;
using RetroComputer.Modding;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Tests;

/// <summary>The career's one screen: its top bar, its drawers and the centre around the workbench.</summary>
public sealed class CareerTests
{
    private readonly ManualTime _time = new();

    private CareerViewModel NewCareer(ILogicChannels? channels = null, TechExplanations? explanations = null)
    {
        var localizer = new Localizer();
        localizer.AddTable("en", """
            {
              "core.ui.career.tech-unlocked": "Tech unlocked: {tech}",
              "core.ui.career.money": "{amount}",
              "core.ui.money": "${amount}",
              "core.ui.career.tech-succeeded": "Tech succeeded: {tech}",
              "core.ui.career.tech-succeeded-and-unlocked": "Tech succeeded: {succeeded}. Tech unlocked: {unlocked}",
              "core.tech.reset.name": "Reset",
              "core.tech.assembly": "Assembly",
              "core.tech.bus-monitor": "Bus monitor",
              "core.test.refused": "Switch the power off first"
            }
            """);
        return new CareerViewModel(localizer, mainMenu: () => { }, time: _time, channels: channels, explanations: explanations);
    }

    [Fact]
    public void A_new_career_shows_the_panels_of_its_start_and_keeps_the_others_for_later()
    {
        var career = NewCareer();

        Assert.Equal([CorePanels.Inventory, CorePanels.Shop], career.Drawers.Left.Tabs.Select(tab => tab.Id));
        Assert.Equal([CorePanels.Instruction, CorePanels.TechTree, CorePanels.Calculator, CorePanels.Datasheet, CorePanels.OpcodeSheet], career.Drawers.Right.Tabs.Select(tab => tab.Id));
        Assert.Empty(career.Drawers.Bottom.Tabs);
        Assert.Equal([CorePanels.ControlPanel], career.Drawers.Top.Tabs.Select(tab => tab.Id));
    }

    [Fact]
    public void A_tech_unlocked_is_announced_then_the_announcement_goes()
    {
        var career = NewCareer();
        Assert.Null(career.Announcement.Text);

        career.OnTechUnlocked(new TechUnlocked("core.reset", "core.tech.reset.name"));
        Assert.Equal("Tech unlocked: Reset", career.Announcement.Text?.Text);

        _time.Advance(TimeSpan.FromSeconds(10));
        Assert.Null(career.Announcement.Text);
    }

    [Fact]
    public void The_logic_thread_s_tech_unlocked_event_is_announced()
    {
        var career = NewCareer(new Telling(new TechUnlocked("core.reset", "core.tech.reset.name")));

        career.Workbench.TakeEvents();

        Assert.Equal("Tech unlocked: Reset", career.Announcement.Text?.Text);
    }

    /// <summary>A career whose techs have explanations, so that a tech announced can be opened.</summary>
    private CareerViewModel CareerWithTechs(params string[] techIds)
    {
        var techs = new TechTree([.. techIds.Select(id => new TechData(id, id + ".name", []))], new PartRegistry());
        var mods = new LoadedMods([], [], [], new PartRegistry(), techs, new Dictionary<string, IFigureKind>(), new NamedValues());
        var career = NewCareer(explanations: TechExplanations.Load(mods, new Localizer()));
        career.Instruction.Update(new CareerSummary(
            1, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(),
            ImmutableSortedSet.CreateRange(StringComparer.Ordinal, techIds)));
        return career;
    }

    [Fact]
    public void A_tech_succeeded_is_announced_and_the_announcement_opens_it()
    {
        var career = CareerWithTechs("core.reset", "core.assembly");

        career.OnEvent(new TechSucceeded("core.assembly", "core.tech.assembly"));
        Assert.Equal("Tech succeeded: Assembly", career.Announcement.Text?.Text);

        career.OpenAnnouncedTechCommand.Execute(null);
        Assert.Equal("core.assembly", career.Instruction.TechId);
        Assert.Null(career.Announcement.Text);
    }

    [Fact]
    public void Several_techs_succeeded_by_one_record_are_announced_one_after_the_other_each_opening_its_tech()
    {
        var career = CareerWithTechs("core.assembly", "core.bus-monitor", "core.reset");

        career.OnEvent(new TechSucceeded("core.assembly", "core.tech.assembly"));
        career.OnEvent(new TechSucceeded("core.bus-monitor", "core.tech.bus-monitor"));
        Assert.Equal("Tech succeeded: Assembly", career.Announcement.Text?.Text);

        _time.Advance(TimeSpan.FromSeconds(6));
        Assert.Equal("Tech succeeded: Bus monitor", career.Announcement.Text?.Text);
        career.OpenAnnouncedTechCommand.Execute(null);
        Assert.Equal("core.bus-monitor", career.Instruction.TechId);
        Assert.Null(career.Announcement.Text);
    }

    [Fact]
    public void An_announcement_opened_by_a_click_gives_way_to_the_next()
    {
        var career = CareerWithTechs("core.assembly", "core.bus-monitor");

        career.OnEvent(new TechSucceeded("core.assembly", "core.tech.assembly"));
        career.OnEvent(new TechSucceeded("core.bus-monitor", "core.tech.bus-monitor"));
        career.OpenAnnouncedTechCommand.Execute(null);

        Assert.Equal("core.assembly", career.Instruction.TechId);
        Assert.Equal("Tech succeeded: Bus monitor", career.Announcement.Text?.Text);
        _time.Advance(TimeSpan.FromSeconds(6));
        Assert.Null(career.Announcement.Text);
    }

    [Fact]
    public void A_tech_succeeded_with_the_record_that_unlocks_another_is_one_announcement_that_opens_the_tech_unlocked()
    {
        var career = CareerWithTechs("core.bus-monitor", "core.reset");

        career.OnEvent(new TechUnlocked("core.reset", "core.tech.reset.name", new TechSucceeded("core.bus-monitor", "core.tech.bus-monitor")));
        Assert.Equal("Tech succeeded: Bus monitor. Tech unlocked: Reset", career.Announcement.Text?.Text);

        career.OpenAnnouncedTechCommand.Execute(null);
        Assert.Equal("core.reset", career.Instruction.TechId);
    }

    [Fact]
    public void The_Instruction_panel_shows_the_tech_the_logic_thread_unlocked()
    {
        var techs = new TechTree([new TechData("core.reset", "core.tech.reset.name", [])], new PartRegistry());
        var mods = new LoadedMods([], [], [], new PartRegistry(), techs, new Dictionary<string, IFigureKind>(), new NamedValues());
        var career = NewCareer(explanations: TechExplanations.Load(mods, new Localizer()));

        career.OnEvent(new TechUnlocked("core.reset", "core.tech.reset.name"));
        career.Instruction.Update(new CareerSummary(
            1, default, ImmutableSortedDictionary.Create<PartAtGrade, int>(),
            ImmutableSortedSet.Create(StringComparer.Ordinal, "core.reset")));

        Assert.Equal("core.reset", career.Instruction.TechId);
        Assert.Same(career.Instruction, career.Drawers.Right.Tabs.Single(tab => tab.Id == CorePanels.Instruction).Content);
        Assert.Same(career.Instruction, career.Drawers.Right.ActiveTab?.Content);
    }

    [Fact]
    public void Hovering_a_reference_in_the_tech_panel_highlights_it_on_the_workbench()
    {
        var career = NewCareer();
        var resb = new ReferenceTarget("core.w65c02s", 40);

        career.Instruction.Hover(resb);
        Assert.Equal(resb, career.Workbench.Highlighted);

        career.Instruction.Hover(null);
        Assert.Null(career.Workbench.Highlighted);
    }

    [Fact]
    public void A_refused_command_shows_its_reason_briefly()
    {
        var career = NewCareer();

        career.OnCommandRefused(new Message("core.test.refused"));
        Assert.Equal("Switch the power off first", career.Refusal.Text?.Text);

        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.NotNull(career.Refusal.Text);

        _time.Advance(TimeSpan.FromSeconds(5));
        Assert.Null(career.Refusal.Text);
    }

    [Fact]
    public void A_second_refusal_shows_for_its_full_time()
    {
        var career = NewCareer();
        career.OnCommandRefused(new Message("core.test.refused"));
        _time.Advance(TimeSpan.FromSeconds(2));

        career.OnCommandRefused(new Message("core.test.refused"));
        _time.Advance(TimeSpan.FromSeconds(2));

        Assert.NotNull(career.Refusal.Text);
    }

    [Fact]
    public void The_zoom_controls_zoom_in_and_out_within_bounds_and_back_to_the_whole_workbench()
    {
        var workbench = NewCareer().Workbench;
        Assert.Equal(1, workbench.Zoom);

        workbench.ZoomInCommand.Execute(null);
        Assert.True(workbench.Zoom > 1);

        for (var i = 0; i < 50; i++)
            workbench.ZoomOutCommand.Execute(null);
        Assert.Equal(WorkbenchViewModel.MinimumZoom, workbench.Zoom);

        workbench.ZoomToFitCommand.Execute(null);
        Assert.Equal(1, workbench.Zoom);
    }

    [Fact]
    public void The_top_bar_shows_the_money_for_the_language()
    {
        var career = NewCareer();

        career.Money = new Money(6240);

        Assert.Equal("$62.40", career.MoneyText.Text);
    }

    /// <summary>Channels that tell the given events, and nothing else.</summary>
    private sealed class Telling(params GameEvent[] events) : ILogicChannels
    {
        private readonly Queue<GameEvent> _events = new(events);

        public void Send(Command command) { }

        public void RequestSnapshot() { }

        public bool TryTakeSnapshot([NotNullWhen(true)] out Snapshot? snapshot)
        {
            snapshot = null;
            return false;
        }

        public bool TryTakeEvent([NotNullWhen(true)] out GameEvent? gameEvent) => _events.TryDequeue(out gameEvent);
    }
}
