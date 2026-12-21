using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The undo and redo of the build in the career's top bar, against a real logic loop run by hand: the buttons, their
/// tooltips, the notice each undo and redo shows, and what the workbench does when its build is taken back.
/// </summary>
public sealed class UndoTests
{
    private const string English = """
        {
          "core.ui.career.undo": "Undo: {step} ({shortcut})",
          "core.ui.career.redo": "Redo: {step} ({shortcut})",
          "core.ui.career.nothing-to-undo": "Nothing to undo ({shortcut})",
          "core.ui.career.nothing-to-redo": "Nothing to redo ({shortcut})",
          "core.ui.career.undone": "Undone: {step}",
          "core.ui.career.redone": "Redone: {step}",
          "core.undo.step.place-part": "place {part}"
        }
        """;

    private const string French = """
        {
          "core.ui.career.undo": "Annuler : {step} ({shortcut})",
          "core.ui.career.redo": "Rétablir : {step} ({shortcut})",
          "core.ui.career.undone": "Annulé : {step}",
          "core.undo.step.place-part": "poser {part}"
        }
        """;

    private static readonly PaintPoint ChipMiddle = new(300, -150);

    private readonly ManualTime _time = new();
    private readonly Localizer _localizer = new();
    private readonly LoopChannels _channels = new(TestParts.Registry(), TestParts.Career());
    private readonly CareerViewModel _career;

    public UndoTests()
    {
        _localizer.AddTable("en", TestParts.Names);
        _localizer.AddTable("en", English);
        _localizer.AddTable("fr", French);
        _career = new CareerViewModel(_localizer, mainMenu: () => { }, time: _time, channels: _channels, parts: TestParts.Registry());
        Frame();
    }

    private void PlaceChip()
    {
        Drop(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Drop(TestParts.Chip.Id, Hole("f10") + ChipMiddle);
    }

    private WorkbenchViewModel Workbench => _career.Workbench;

    private static string Undo => CareerViewModel.UndoShortcut;

    private static string Redo => CareerViewModel.RedoShortcut;

    private void Frame()
    {
        _channels.RequestSnapshot();
        if (_channels.TryTakeSnapshot(out var snapshot))
            _career.OnSnapshot(snapshot);
        while (_channels.TryTakeEvent(out var gameEvent))
            _career.OnEvent(gameEvent);
    }

    private void Drop(string partId, PaintPoint at)
    {
        Workbench.DropPart(partId, at);
        Frame();
        Frame();
    }

    private static PaintPoint Hole(string name)
    {
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == name);
        return new PaintPoint(hole.XMils, hole.YMils);
    }

    private IEnumerable<string> Placed => Workbench.Layout.Parts.Select(part => part.Part.Part.PartId);

    [Fact]
    public void The_buttons_are_greyed_while_their_stack_is_empty_and_their_tooltips_say_the_shortcut_and_the_step()
    {
        Assert.False(_career.CanUndo);
        Assert.False(_career.UndoCommand.CanExecute(null));
        Assert.False(_career.RedoCommand.CanExecute(null));
        Assert.Equal($"Nothing to undo ({Undo})", _career.UndoTip.Text);
        Assert.Equal($"Nothing to redo ({Redo})", _career.RedoTip.Text);

        PlaceChip();

        Assert.True(_career.UndoCommand.CanExecute(null));
        Assert.Equal($"Undo: place 74HC00 ({Undo})", _career.UndoTip.Text);
        Assert.False(_career.RedoCommand.CanExecute(null));

        _career.UndoCommand.Execute(null);
        Frame();

        Assert.Equal($"Undo: place Breadboard ({Undo})", _career.UndoTip.Text);
        Assert.True(_career.CanRedo);
        Assert.True(_career.RedoCommand.CanExecute(null));
        Assert.Equal($"Redo: place 74HC00 ({Redo})", _career.RedoTip.Text);
    }

    [Fact]
    public void An_undo_takes_the_part_off_and_says_so_for_a_while_and_a_redo_puts_it_back()
    {
        PlaceChip();
        Assert.Contains(TestParts.Chip.Id, Placed);
        Assert.Equal(2, Workbench.Inventory.Items.Single(item => item.PartId == TestParts.Chip.Id).Count);

        _career.UndoCommand.Execute(null);
        Frame();

        Assert.DoesNotContain(TestParts.Chip.Id, Placed);
        Assert.Equal(3, Workbench.Inventory.Items.Single(item => item.PartId == TestParts.Chip.Id).Count);
        Assert.Equal("Undone: place 74HC00", _career.UndoNotice.Text?.Text);
        _time.Advance(TimeSpan.FromSeconds(2.1));
        Assert.False(_career.UndoNotice.IsShown);

        _career.RedoCommand.Execute(null);
        Frame();

        Assert.Contains(TestParts.Chip.Id, Placed);
        Assert.Equal("Redone: place 74HC00", _career.UndoNotice.Text?.Text);
    }

    [Fact]
    public void Nothing_to_undo_shows_no_notice_and_no_refusal()
    {
        _career.UndoCommand.Execute(null);
        _career.UndoCommand.Execute(null);
        Frame();
        _career.RedoCommand.Execute(null);
        Workbench.Redo();
        Frame();

        Assert.Empty(Placed);
        Assert.False(_career.UndoNotice.IsShown);
        Assert.False(_career.Refusal.IsShown);
        Assert.False(_career.UndoCommand.CanExecute(null));
    }

    [Fact]
    public void Tooltip_and_notice_are_translated_again_when_the_language_changes()
    {
        PlaceChip();
        _career.UndoCommand.Execute(null);
        Frame();

        _localizer.Language = "fr";

        Assert.Equal($"Annuler : poser Breadboard ({Undo})", _career.UndoTip.Text);
        Assert.Equal($"Rétablir : poser 74HC00 ({Redo})", _career.RedoTip.Text);
        Assert.Equal("Annulé : poser 74HC00", _career.UndoNotice.Text?.Text);
    }

    [Fact]
    public void A_selected_part_an_undo_takes_off_is_no_longer_selected_a_part_given_back_is_not_and_the_view_stays()
    {
        PlaceChip();
        Workbench.Select(Hole("f10") + ChipMiddle);
        Assert.NotNull(Workbench.Selected);
        Workbench.ZoomAround(2, 100, 100);
        Workbench.PanBy(30, 40);
        var (zoom, x, y) = (Workbench.Zoom, Workbench.PanX, Workbench.PanY);

        _career.UndoCommand.Execute(null);
        Frame();
        Assert.Null(Workbench.Selected);

        _career.RedoCommand.Execute(null);
        Frame();
        Assert.Contains(TestParts.Chip.Id, Placed);
        Assert.Null(Workbench.Selected);
        Assert.Equal((zoom, x, y), (Workbench.Zoom, Workbench.PanX, Workbench.PanY));
    }

    [Fact]
    public void The_commands_sent_are_undo_and_redo_of_the_workbench_on_screen()
    {
        PlaceChip();
        _career.UndoCommand.Execute(null);
        _career.RedoCommand.Execute(null);

        Assert.IsType<Redo>(_channels.Sent[^1]);
        Assert.IsType<Undo>(_channels.Sent[^2]);
    }
}
