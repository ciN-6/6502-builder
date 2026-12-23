using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Look;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>What the player sees of the notifications and the purchase popup: their frame, mark and colours by kind, the clickable announcement, the popup's title and keys.</summary>
public sealed class NoticesViewTests
{
    private readonly FakeChannels _channels = new(TestParts.Registry(), TestParts.Career);
    private readonly Window _window;
    private readonly CareerViewModel _career;

    public NoticesViewTests()
    {
        CurrentApp.Localizer.AddTable("en", TestParts.Names);
        var shell = new ShellViewModel(CurrentApp.Localizer, quit: () => { }, _channels, TestParts.Registry());
        _window = new MainWindow { DataContext = shell };
        _window.Show();
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        _career = Assert.IsType<CareerViewModel>(shell.CurrentScreen);
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1)
            && !_window.GetVisualDescendants().OfType<MainMenuView>().Any());
        _career.Announcement.Hide();
        _career.Refusal.Hide();
        _channels.Sent.Clear();
        CurrentApp.Localizer.Language = "en";
    }

    private static bool IsUnderlined(TextBlock text) =>
        text.TextDecorations?.Any(decoration => decoration.Location == TextDecorationLocation.Underline) == true;

    private static Color ColorOf(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;

    private static Color Of(PaletteRole role) => ColorOf(Roles.Of(role));

    private void Settled()
    {
        Dispatcher.UIThread.RunJobs();
        Render();
    }

    private static IEnumerable<Icon> VisibleIcons(Visual root) =>
        root.GetVisualDescendants().OfType<Icon>().Where(icon => icon.IsEffectivelyVisible);

    private static void AssertFrame(Border notice, PaletteRole background, PaletteRole frame)
    {
        Assert.Equal(new Thickness(2), notice.BorderThickness);
        Assert.Equal(new CornerRadius(0), notice.CornerRadius);
        Assert.Equal(default, notice.BoxShadow);
        Assert.Equal(Of(background), ColorOf(notice.Background));
        Assert.Equal(Of(frame), ColorOf(notice.BorderBrush));
    }

    private void Burn() => _career.OnEvent(new PartBurntOut(1, 5, "test.chip", TestParts.Chip.NameKey, 0, null));

    [AvaloniaFact]
    public void A_refusal_has_the_frame_and_colours_of_trouble_and_the_alert_mark()
    {
        _career.OnCommandRefused(new Message("core.test.refused"));
        Settled();

        var refusal = Find<Border>(_window, "Refusal");
        AssertFrame(refusal, PaletteRole.TroubleBackground, PaletteRole.TroubleFrame);
        Assert.Equal([IconKind.Alert], VisibleIcons(refusal).Select(icon => icon.Kind));
    }

    [AvaloniaFact]
    public void A_burnt_part_takes_the_place_of_an_announcement_in_the_colours_of_trouble_with_no_link()
    {
        Burn();
        Settled();

        var announcement = Find<Border>(_window, "Announcement");
        AssertFrame(announcement, PaletteRole.TroubleBackground, PaletteRole.TroubleFrame);
        Assert.Equal([IconKind.Alert], VisibleIcons(announcement).Select(icon => icon.Kind));
        Assert.False(IsUnderlined(AnnouncementText));
    }

    private TextBlock AnnouncementText => Find<TextBlock>(_window, "AnnouncementText");

    [AvaloniaFact]
    public void The_announcement_of_a_tech_is_news_with_a_star_an_underlined_name_and_an_arrow()
    {
        _career.OnEvent(new TechUnlocked("core.reset", "core.tech.reset"));
        Settled();

        var announcement = Find<Border>(_window, "Announcement");
        AssertFrame(announcement, PaletteRole.NewBackground, PaletteRole.NewFrame);
        Assert.Equal([IconKind.News, IconKind.Hand], VisibleIcons(announcement).Select(icon => icon.Kind));
        Assert.True(IsUnderlined(AnnouncementText));
    }

    [AvaloniaFact]
    public void The_announcement_of_a_tech_is_inverted_under_the_pointer()
    {
        _career.OnEvent(new TechUnlocked("core.reset", "core.tech.reset"));
        Settled();
        var button = Find<Button>(_window, "AnnouncementButton");
        Assert.NotEqual(Of(PaletteRole.NewFrame), ColorOf(Background(button)));

        _window.MouseMove(Centre(_window, button));
        Settled();

        Assert.Equal(Of(PaletteRole.NewFrame), ColorOf(Background(button)));
        Assert.Equal(Of(PaletteRole.OnAccent), ColorOf(Foreground(button)));
    }

    private static IBrush? Background(Button button) =>
        button.GetVisualDescendants().OfType<ContentPresenter>().First(presenter => presenter.Name == "PART_ContentPresenter").Background;

    private static IBrush? Foreground(Button button) =>
        button.GetVisualDescendants().OfType<ContentPresenter>().First(presenter => presenter.Name == "PART_ContentPresenter").Foreground;

    [AvaloniaFact]
    public void Clicking_the_announcement_of_a_tech_takes_it_away_but_that_of_a_burnt_part_opens_nothing_and_stays()
    {
        _career.OnEvent(new TechUnlocked("core.reset", "core.tech.reset"));
        Settled();
        Click(_window, Find<Button>(_window, "AnnouncementButton"));
        Assert.False(_career.Announcement.IsShown);

        Burn();
        Settled();
        Click(_window, Find<Border>(_window, "Announcement"));
        Assert.True(_career.Announcement.IsShown);
    }

    [AvaloniaFact]
    public void An_undo_and_a_redo_are_told_in_a_neutral_frame_with_their_own_icon()
    {
        var step = new UndoStepDescription(UndoKeys.PlacePart, [EventArgument.Key("part", TestParts.Chip.NameKey)]);
        _career.OnEvent(new Undone(1, step));
        Settled();

        var notice = Find<Border>(_window, "UndoNotice");
        AssertFrame(notice, PaletteRole.PanelBackground, PaletteRole.FrameStroke);
        Assert.Equal([IconKind.Undo], VisibleIcons(notice).Select(icon => icon.Kind));

        _career.OnEvent(new Redone(2, step));
        Settled();
        Assert.Equal([IconKind.Redo], VisibleIcons(notice).Select(icon => icon.Kind));
    }

    private void OpenPopup(UndoDirection direction = UndoDirection.Undo, string? refusalKey = null)
    {
        _career.OnEvent(new CopyNeeded(
            direction, new UndoStepDescription(UndoKeys.PlacePart, [EventArgument.Key("part", TestParts.Chip.NameKey)]),
            TestParts.Chip.Id, null, new Money(100)) { RefusalKey = refusalKey });
        Settled();
    }

    [AvaloniaTheory]
    [InlineData("en", "Missing copy")]
    [InlineData("fr", "Copie manquante")]
    public void The_popup_title_is_short_at_32_pixels_on_one_line_inside_the_frame(string language, string title)
    {
        CurrentApp.Localizer.Language = language;
        OpenPopup();

        var frame = Find<TitledFrame>(_window, "CopyFrame");
        var text = frame.GetVisualDescendants().OfType<TextBlock>().First(block => block.Name == "PART_Title");
        Assert.Equal(title, text.Text);
        Assert.Equal(32, text.FontSize);
        Assert.True(text.Bounds.Height < 2 * text.FontSize, $"The title is {text.Bounds.Height} high: it wraps.");
        Assert.True(text.Bounds.Right <= frame.Bounds.Width, "The title goes out of the frame.");
        CurrentApp.Localizer.Language = "en";
    }

    [AvaloniaFact]
    public void The_popup_has_its_veil_and_frame_without_a_hard_coded_colour_shadow_or_rounded_corner()
    {
        OpenPopup();

        var popup = Find<Border>(_window, "CopyPopup");
        var borders = popup.GetVisualDescendants().OfType<Border>().ToList();
        Assert.All(borders, border =>
        {
            Assert.Equal(new CornerRadius(0), border.CornerRadius);
            Assert.Equal(default, border.BoxShadow);
        });
        var frame = Find<TitledFrame>(_window, "CopyFrame");
        Assert.Equal(Of(PaletteRole.FrameStroke), ColorOf(frame.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_Frame").BorderBrush));
    }

    [AvaloniaFact]
    public void The_sentence_is_under_the_title_and_the_buttons_carry_their_keys()
    {
        OpenPopup(UndoDirection.Redo);

        Assert.Equal("Cannot redo: place 74HC00", Find<TextBlock>(_window, "CopySentence").Text);
        var buy = Find<Button>(_window, "CopyBuyButton");
        var refuse = Find<Button>(_window, "CopyRefuseButton");
        Assert.Equal("Enter", Find<TextBlock>(buy, "CopyBuyKey").Text);
        Assert.Equal("Esc", Find<TextBlock>(refuse, "CopyRefuseKey").Text);
        Assert.True(IsUnderlined(Find<TextBlock>(buy, "CopyBuyKey")));
    }

    [AvaloniaFact]
    public void Buy_is_in_the_accent_while_it_can_be_pressed()
    {
        OpenPopup();

        var buy = Find<Button>(_window, "CopyBuyButton");
        Assert.True(buy.IsEffectivelyEnabled);
        Assert.Equal(Of(PaletteRole.Accent), ColorOf(Background(buy)));
        Assert.Equal(Of(PaletteRole.OnAccent), ColorOf(Foreground(buy)));
    }

    [AvaloniaFact]
    public void When_buying_is_impossible_Buy_is_greyed_and_the_reason_comes_with_the_alert_mark()
    {
        OpenPopup(refusalKey: RejectionKeys.PartNotAvailable);

        var buy = Find<Button>(_window, "CopyBuyButton");
        Assert.False(buy.IsEffectivelyEnabled);
        Assert.Equal(Of(PaletteRole.DisabledText), ColorOf(Foreground(buy)));
        var presenter = buy.GetVisualDescendants().OfType<ContentPresenter>().First(p => p.Name == "PART_ContentPresenter");
        Assert.Equal(Of(PaletteRole.SubtleBorder), ColorOf(presenter.BorderBrush));
        var reason = Find<Border>(_window, "CopyReasonRow");
        Assert.True(reason.IsEffectivelyVisible);
        Assert.Equal([IconKind.Alert], VisibleIcons(reason).Select(icon => icon.Kind));
        Assert.Equal(Of(PaletteRole.TroubleText), ColorOf(Find<TextBlock>(_window, "CopyReason").Foreground));
    }

    [AvaloniaFact]
    public void Without_a_reason_the_row_of_the_reason_is_hidden()
    {
        OpenPopup();

        Assert.False(Find<Border>(_window, "CopyReasonRow").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void The_notices_and_the_popup_are_rendered_for_review()
    {
        _career.OnEvent(new TechUnlocked("core.reset", "core.tech.reset"));
        _career.OnCommandRefused(new Message("core.test.refused"));
        Settled();
        Screenshots.Save(_window, "notices.png");

        OpenPopup(refusalKey: RejectionKeys.PartNotAvailable);
        Screenshots.Save(_window, "copy-popup.png");
    }
}
