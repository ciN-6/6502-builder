using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>Ctrl+Z routed during a gesture: it cancels the gesture like Escape, and with a part in hand only it undoes.</summary>
public sealed class UndoGestureViewTests
{
    private static readonly PaintPoint ChipMiddle = new(300, -150);
    private readonly FakeChannels _channels = new(TestParts.Registry(), TestParts.Career);
    private readonly Window _window;
    private readonly CareerViewModel _career;

    public UndoGestureViewTests()
    {
        CurrentApp.Localizer.AddTable("en", TestParts.Names);
        var shell = new ShellViewModel(CurrentApp.Localizer, quit: () => { }, _channels, TestParts.Registry());
        _window = new MainWindow { DataContext = shell };
        _window.Show();
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        _career = Assert.IsType<CareerViewModel>(shell.CurrentScreen);
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1)
            && !_window.GetVisualDescendants().OfType<MainMenuView>().Any());
        for (var i = 0; i < 3; i++)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }

        _career.Workbench.DropPart(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Until(() =>
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            return _career.Workbench.Layout.Part(1) is not null;
        });
        _channels.Sent.Clear();
    }

    private WorkbenchViewModel Workbench => _career.Workbench;

    private Point OnScreen(PaintPoint point)
    {
        var layers = Find<Panel>(_window, "Layers");
        var scale = WorkbenchViewModel.PixelsPerMil;
        return layers.TranslatePoint(new Point(point.X * scale, point.Y * scale), _window)!.Value;
    }

    private static PaintPoint Hole(string name)
    {
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == name);
        return new PaintPoint(hole.XMils, hole.YMils);
    }

    private Control ChipLine() =>
        _window.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("inventory-item") && border.DataContext is InventoryItemViewModel item && item.PartId == TestParts.Chip.Id);

    private void CtrlZ()
    {
        _window.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, null);
        Dispatcher.UIThread.RunJobs();
    }

    private void CtrlShiftZ()
    {
        _window.KeyPress(Key.Z, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.Z, null);
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void Ctrl_Shift_Z_during_a_drag_from_the_inventory_sends_no_Redo()
    {
        var at = OnScreen(Hole("f30") + ChipMiddle);
        _window.MouseDown(Centre(_window, ChipLine()), MouseButton.Left);
        _window.MouseMove(at, RawInputModifiers.LeftMouseButton);

        CtrlShiftZ();
        _window.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotContain(_channels.Sent, command => command is Redo);
    }

    [AvaloniaFact]
    public void Ctrl_Shift_Z_while_a_part_is_moved_sends_no_Redo_and_keeps_the_gesture()
    {
        var chipAt = Hole("f10") + ChipMiddle;
        Workbench.DropPart(TestParts.Chip.Id, chipAt);
        Until(() =>
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            return Workbench.Layout.Parts.Count == 2;
        });
        _channels.Sent.Clear();
        _window.MouseDown(OnScreen(chipAt), MouseButton.Left);
        _window.MouseMove(OnScreen(chipAt + new PaintPoint(600, 0)), RawInputModifiers.LeftMouseButton);
        Assert.True(Workbench.IsMoving);

        CtrlShiftZ();

        Assert.True(Workbench.IsMoving);
        Assert.DoesNotContain(_channels.Sent, command => command is Redo);
    }

    [AvaloniaFact]
    public void A_drag_whose_hand_was_emptied_otherwise_ends_with_Ctrl_Z_and_the_next_one_undoes()
    {
        var at = OnScreen(Hole("f30") + ChipMiddle);
        _window.MouseDown(Centre(_window, ChipLine()), MouseButton.Left);
        _window.MouseMove(at, RawInputModifiers.LeftMouseButton);
        Workbench.Inventory.EmptyHand();

        CtrlZ();
        Assert.DoesNotContain(_channels.Sent, command => command is Undo);
        CtrlZ();

        Assert.Contains(_channels.Sent, command => command is Undo);
    }

    [AvaloniaFact]
    public void Ctrl_Z_during_a_drag_from_the_inventory_empties_the_hand_and_sends_nothing()
    {
        var at = OnScreen(Hole("f30") + ChipMiddle);
        _window.MouseDown(Centre(_window, ChipLine()), MouseButton.Left);
        _window.MouseMove(at, RawInputModifiers.LeftMouseButton);

        CtrlZ();
        _window.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Null(Workbench.Inventory.InHand);
        Assert.DoesNotContain(_channels.Sent, command => command is Undo or PlacePart);
    }

    [AvaloniaFact]
    public void Ctrl_Z_with_a_part_in_hand_and_no_drag_sends_Undo_and_the_hand_stays_full()
    {
        Workbench.Inventory.TakeCommand.Execute(Workbench.Inventory.Items.Single(item => item.PartId == TestParts.Chip.Id));

        CtrlZ();

        Assert.Contains(_channels.Sent, command => command is Undo);
        Assert.Equal(TestParts.Chip.Id, Workbench.Inventory.InHand?.PartId);
    }

    [AvaloniaFact]
    public void Ctrl_Z_while_a_part_is_moved_puts_it_back_and_sends_nothing()
    {
        var chipAt = Hole("f10") + ChipMiddle;
        Workbench.DropPart(TestParts.Chip.Id, chipAt);
        Until(() =>
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            return Workbench.Layout.Parts.Count == 2;
        });
        _channels.Sent.Clear();
        _window.MouseDown(OnScreen(chipAt), MouseButton.Left);
        _window.MouseMove(OnScreen(chipAt + new PaintPoint(600, 0)), RawInputModifiers.LeftMouseButton);
        Assert.True(Workbench.IsMoving);

        CtrlZ();
        _window.MouseUp(OnScreen(chipAt + new PaintPoint(600, 0)), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.False(Workbench.IsMoving);
        Assert.Empty(_channels.Sent);
    }
}
