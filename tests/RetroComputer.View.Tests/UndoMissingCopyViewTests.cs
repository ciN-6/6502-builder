using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The popup that offers to buy a copy an undo or a redo lacks: shown above the career, Enter buys, Escape refuses.</summary>
public sealed class UndoMissingCopyViewTests
{
    private readonly FakeChannels _channels = new(TestParts.Registry(), TestParts.Career);
    private readonly Window _window;
    private readonly CareerViewModel _career;

    public UndoMissingCopyViewTests()
    {
        CurrentApp.Localizer.AddTable("en", TestParts.Names);
        var shell = new ShellViewModel(CurrentApp.Localizer, quit: () => { }, _channels, TestParts.Registry());
        _window = new MainWindow { DataContext = shell };
        _window.Show();
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        _career = Assert.IsType<CareerViewModel>(shell.CurrentScreen);
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1)
            && !_window.GetVisualDescendants().OfType<MainMenuView>().Any());
        _channels.Sent.Clear();
    }

    private static CopyNeeded Needed(UndoDirection direction) => new(
        direction, new UndoStepDescription(UndoKeys.PlacePart, [EventArgument.Key("part", TestParts.Chip.NameKey)]),
        TestParts.Chip.Id, null, new Money(100));

    private void Show(UndoDirection direction)
    {
        _career.OnEvent(Needed(direction));
        Dispatcher.UIThread.RunJobs();
        Render();
    }

    private void Press(Key key)
    {
        _window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    private Border Popup => Find<Border>(_window, "CopyPopup");

    [AvaloniaFact]
    public void The_popup_is_shown_only_while_a_copy_is_needed_with_a_buy_and_a_refuse_button()
    {
        Assert.False(Popup.IsVisible);

        Show(UndoDirection.Redo);

        Assert.True(Popup.IsVisible);
        Assert.True(Find<Button>(_window, "CopyBuyButton").IsEffectivelyEnabled);
        Assert.NotNull(Find<Button>(_window, "CopyRefuseButton"));
    }

    [AvaloniaFact]
    public void Enter_buys_and_sends_the_command_again_with_buy_missing()
    {
        Show(UndoDirection.Redo);

        Press(Key.Enter);

        var redo = Assert.IsType<Redo>(Assert.Single(_channels.Sent));
        Assert.True(redo.BuyMissing);
        Assert.False(Popup.IsVisible);
    }

    [AvaloniaFact]
    public void Escape_closes_the_popup_and_sends_nothing()
    {
        Show(UndoDirection.Undo);

        Press(Key.Escape);

        Assert.Empty(_channels.Sent);
        Assert.False(Popup.IsVisible);
    }

    [AvaloniaFact]
    public void The_buttons_buy_and_refuse_too()
    {
        Show(UndoDirection.Undo);
        Click(_window, Find<Button>(_window, "CopyBuyButton"));
        var undo = Assert.IsType<Undo>(Assert.Single(_channels.Sent));
        Assert.True(undo.BuyMissing);

        Show(UndoDirection.Redo);
        Click(_window, Find<Button>(_window, "CopyRefuseButton"));
        Assert.Single(_channels.Sent);
        Assert.False(Popup.IsVisible);
    }

    [AvaloniaFact]
    public void While_the_popup_is_open_the_undo_shortcut_does_nothing()
    {
        Show(UndoDirection.Redo);

        _window.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, null);
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(_channels.Sent);
        Assert.True(Popup.IsVisible);
    }
}
