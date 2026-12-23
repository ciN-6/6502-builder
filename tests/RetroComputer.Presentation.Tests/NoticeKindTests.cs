using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.Presentation.Tests;

/// <summary>Each notification tells the view whether it is good news or trouble, which the view turns into colours and a mark.</summary>
public sealed class NoticeKindTests
{
    private readonly ManualTime _time = new();

    private CareerViewModel Career()
    {
        var localizer = new Localizer();
        localizer.AddTable("en", """
            {
              "core.ui.career.tech-unlocked": "Tech unlocked: {tech}",
              "core.ui.career.tech-succeeded": "Tech succeeded: {tech}",
              "core.ui.career.part-burnt-out": "Burnt out: {part}, too much current",
              "core.ui.career.undone": "Undone: {step}",
              "core.ui.career.redone": "Redone: {step}",
              "core.undo.step.place-part": "place {part}",
              "test.part.lamp": "Lamp"
            }
            """);
        return new CareerViewModel(localizer, mainMenu: () => { }, time: _time);
    }

    private static UndoStepDescription Step() => new(UndoKeys.PlacePart, [EventArgument.Key("part", "test.part.lamp")]);

    [Fact]
    public void A_tech_unlocked_or_succeeded_is_news_and_opens_its_tech()
    {
        var career = Career();

        career.OnEvent(new TechUnlocked("core.reset", "core.tech.reset"));
        Assert.Equal(NoticeKind.News, career.Announcement.Kind);
        Assert.True(career.AnnouncementOpensTech);

        career.BeginEvents();
        career.OnEvent(new TechSucceeded("core.assembly", "core.tech.assembly"));
        Assert.Equal(NoticeKind.News, career.Announcement.Kind);
        Assert.True(career.AnnouncementOpensTech);
    }

    [Fact]
    public void A_burnt_part_is_trouble_in_the_place_of_an_announcement_and_opens_nothing()
    {
        var career = Career();

        career.OnEvent(new PartBurntOut(1, 5, "test.lamp", "test.part.lamp", 0, null));

        Assert.True(career.Announcement.IsShown);
        Assert.Equal(NoticeKind.Trouble, career.Announcement.Kind);
        Assert.False(career.AnnouncementOpensTech);
    }

    [Fact]
    public void A_news_after_a_trouble_gets_its_own_kind_back_and_nothing_is_openable_once_it_is_gone()
    {
        var career = Career();
        career.OnEvent(new PartBurntOut(1, 5, "test.lamp", "test.part.lamp", 0, null));

        career.BeginEvents();
        career.OnEvent(new TechSucceeded("core.assembly", "core.tech.assembly"));
        Assert.Equal(NoticeKind.News, career.Announcement.Kind);
        Assert.True(career.AnnouncementOpensTech);

        _time.Advance(TimeSpan.FromSeconds(6));
        Assert.False(career.Announcement.IsShown);
        Assert.False(career.AnnouncementOpensTech);
    }

    [Fact]
    public void A_refusal_is_trouble()
    {
        var career = Career();

        career.OnCommandRefused(new Message("core.test.refused"));

        Assert.Equal(NoticeKind.Trouble, career.Refusal.Kind);
    }

    [Fact]
    public void An_undo_and_a_redo_are_told_apart_for_their_icon()
    {
        var career = Career();

        career.OnEvent(new Undone(1, Step()));
        Assert.Equal(NoticeKind.Undone, career.UndoNotice.Kind);

        career.OnEvent(new Redone(2, Step()));
        Assert.Equal(NoticeKind.Redone, career.UndoNotice.Kind);
    }
}
