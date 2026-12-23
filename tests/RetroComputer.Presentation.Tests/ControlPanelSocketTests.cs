using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The sockets of the Control panel over a real logic loop run by hand: a section for each part that declares a socket, a
/// chip dragged in from the breadboard, put in from the hand or dragged back out, and the section's own Read and Write.
/// </summary>
public sealed class ControlPanelSocketTests
{
    /// <summary>A part no mod of the game knows, with a socket and no control: it gets its section by the socket alone.</summary>
    private static readonly PartData Cradle = new(
        "test.cradle", "test.part.cradle", [], new HeaderPackage(1200, 800, []), new Money(10),
        isEquipment: true, socket: new SocketData(28, DipWidth.Wide, 300, 400));

    private readonly Localizer _localizer = new();
    private readonly LoopChannels _channels;
    private readonly Career _career;
    private readonly CareerViewModel _view;

    public ControlPanelSocketTests()
    {
        _localizer.AddTable("en", """
            {
              "core.part.at28c256": "28C256 EEPROM, 32 KiB",
              "core.part.programmer": "Programmer",
              "test.part.cradle": "Cradle",
              "core.ui.controls.numbered": "{part} {number}"
            }
            """);
        var registry = TestParts.Registry();
        registry.Register(At28C256.Data);
        registry.Register(Programmer.Data);
        registry.Register(Cradle);
        _career = new Career(new Money(100_000));
        _career.Inventory.Add(Breadboard.Data.Id);
        _career.Inventory.Add(At28C256.Data.Id, 3);
        _career.Inventory.Add(Programmer.Data.Id, 2);
        _career.Inventory.Add(Cradle.Id);
        _career.Inventory.Add(TestParts.Chip.Id);
        _channels = new LoopChannels(registry, _career);
        _view = new CareerViewModel(_localizer, mainMenu: () => { }, time: new ManualTime(), channels: _channels, parts: registry);
        Frame();
    }

    private WorkbenchViewModel Workbench => _view.Workbench;

    private ControlPanelViewModel Panel => _view.ControlPanel;

    private void Frame()
    {
        _channels.RequestSnapshot();
        if (_channels.TryTakeSnapshot(out var snapshot))
            _view.OnSnapshot(snapshot);
        while (_channels.TryTakeEvent(out var gameEvent))
            _view.OnEvent(gameEvent);
    }

    private void Settle()
    {
        Frame();
        Frame();
    }

    private int Place(string partId, PaintPoint at)
    {
        var before = Workbench.Layout.Parts.Select(part => part.Part.Part.Id).ToHashSet();
        Workbench.DropPart(partId, at);
        Settle();
        return Workbench.Layout.Parts.Select(part => part.Part.Part.Id).Single(id => !before.Contains(id));
    }

    /// <summary>The breadboard, then an EEPROM with pin 1 on f10; returns the EEPROM's id.</summary>
    private int PlaceBoardAndChip()
    {
        Place(Breadboard.Data.Id, new PaintPoint(3100, 850));
        var body = PackageGeometry.Body(At28C256.Data, PackageGeometry.PinOffsets(At28C256.Data));
        return Place(At28C256.Data.Id, Hole("f10") + body.Centre);
    }

    private ControlSectionViewModel SectionOf(int placedId) => Panel.Sections.Single(section => section.PlacedId == placedId);

    private LaidPart Laid(int placedId) => Workbench.Layout.Part(placedId)!;

    private static PaintPoint Hole(string name)
    {
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == name);
        return new PaintPoint(hole.XMils, hole.YMils);
    }

    private void Drag(PaintPoint from, PaintPoint to)
    {
        Assert.True(Workbench.GrabPart(from));
        Workbench.MoveGrabbedTo(to);
        Workbench.DropGrabbed(to);
        Settle();
    }

    /// <summary>The chip dragged from the breadboard and let go over the socket of a section.</summary>
    private void DragToSocket(int chipId, ControlSectionViewModel section)
    {
        Assert.True(Workbench.GrabPart(Laid(chipId).Bounds.Centre));
        Workbench.MoveGrabbedTo(Laid(chipId).Bounds.Centre + new PaintPoint(40, 40));
        Workbench.DropGrabbedOnSocket(section.Socket!.ProgrammerId);
        Settle();
    }

    /// <summary>The chip taken out of the socket of the panel and let go on the breadboard, pin 1 on a hole.</summary>
    private void DragOut(int chipId, string hole)
    {
        var chip = Laid(chipId);
        Assert.True(Workbench.GrabPlaced(chipId));
        var at = Hole(hole) + (chip.Bounds.Centre - chip.Origin);
        Workbench.MoveGrabbedTo(at);
        Assert.False(Workbench.Preview!.IsBlocked);
        Workbench.DropGrabbed(at);
        Settle();
    }

    private void Take(string partId) =>
        Workbench.Inventory.TakeCommand.Execute(Workbench.Inventory.Items.Single(item => item.PartId == partId));

    [Fact]
    public void A_programmer_gets_a_section_with_an_empty_socket_and_so_does_a_part_no_mod_of_the_game_knows()
    {
        var programmer = Place(Programmer.Data.Id, new PaintPoint(8200, 950));
        var cradle = Place(Cradle.Id, new PaintPoint(8200, 3000));

        Assert.Equal(["Programmer", "Cradle"], Panel.Sections.Select(section => section.Title.Text));
        Assert.All(Panel.Sections, section => Assert.NotNull(section.Socket));
        Assert.All(Panel.Sections, section => Assert.Empty(section.Controls));
        Assert.All(Panel.Sections, section => Assert.False(section.Socket!.HasChip));
        Assert.Equal([programmer, cradle], Panel.Sections.Select(section => section.Socket!.ProgrammerId));
        Assert.Null(SectionOf(programmer).Socket!.ChipName);
    }

    [Fact]
    public void A_part_with_neither_control_nor_socket_gets_no_section()
    {
        Place(Breadboard.Data.Id, new PaintPoint(3100, 850));

        Assert.Empty(Panel.Sections);
    }

    [Fact]
    public void A_chip_dragged_from_the_breadboard_to_the_socket_enters_with_its_bytes_and_goes_back_with_them_each_a_single_Undo_step()
    {
        var chip = PlaceBoardAndChip();
        var programmer = Place(Programmer.Data.Id, new PaintPoint(8200, 950));
        var socket = SectionOf(programmer).Socket!;

        DragToSocket(chip, SectionOf(programmer));
        Assert.IsType<MoveChipToProgrammer>(_channels.Sent[^1]);
        Assert.True(socket.HasChip);
        Assert.Equal(chip, socket.ChipId);
        Assert.Equal("28C256 EEPROM, 32 KiB", socket.ChipName!.Text);
        Assert.Equal(programmer, Laid(chip).Part.Part.Socket);

        _channels.Send(new FillEditorImage(900, 0xEA));
        socket.WriteChipCommand.Execute(null);
        Settle();
        DragOut(chip, "f10");
        Assert.False(socket.HasChip);
        Assert.Null(Laid(chip).Part.Part.Socket);
        Assert.All(_career.MainWorkbench.Build.Content(chip).ToArray(), value => Assert.Equal(0xEA, value));

        // Leaving was one step: one Undo puts the chip back in the socket, one more takes it out of it again.
        Workbench.Undo();
        Settle();
        Assert.True(socket.HasChip);
        Assert.All(_career.MainWorkbench.Build.Content(chip).ToArray(), value => Assert.Equal(0xEA, value));
        Workbench.Undo();
        Settle();
        Assert.True(socket.HasChip);
        Workbench.Undo();
        Settle();
        Assert.False(socket.HasChip);
        Assert.Null(Laid(chip).Part.Part.Socket);
    }

    [Fact]
    public void A_chip_taken_out_of_the_socket_is_previewed_as_any_move_and_cancelled_it_stays_where_it_was()
    {
        var chip = PlaceBoardAndChip();
        var programmer = Place(Programmer.Data.Id, new PaintPoint(8200, 950));
        DragToSocket(chip, SectionOf(programmer));
        var sent = _channels.Sent.Count;

        Assert.True(Workbench.GrabPlaced(chip));
        Assert.Null(Workbench.Preview);
        Workbench.MoveGrabbedTo(Hole("f20") + (Laid(chip).Bounds.Centre - Laid(chip).Origin));
        Assert.NotNull(Workbench.Preview);
        Assert.Equal(chip, Workbench.Preview.PlacedId);

        // Over the panel again, there is nothing to show; Escape or letting go there leaves the chip in its socket.
        Workbench.ParkGrabbed();
        Assert.Null(Workbench.Preview);
        Workbench.MoveGrabbedTo(Hole("f20"));
        Workbench.CancelMove();
        Settle();

        Assert.Null(Workbench.Preview);
        Assert.Equal(sent, _channels.Sent.Count);
        Assert.True(SectionOf(programmer).Socket!.HasChip);
        Assert.Equal(programmer, Laid(chip).Part.Part.Socket);
    }

    [Fact]
    public void A_chip_dragged_from_the_breadboard_and_cancelled_stays_in_its_holes()
    {
        var chip = PlaceBoardAndChip();
        Place(Programmer.Data.Id, new PaintPoint(8200, 950));
        var sent = _channels.Sent.Count;

        Assert.True(Workbench.GrabPart(Laid(chip).Bounds.Centre));
        Workbench.MoveGrabbedTo(Laid(chip).Bounds.Centre + new PaintPoint(500, 0));
        Workbench.CancelMove();
        Settle();

        Assert.Equal(sent, _channels.Sent.Count);
        Assert.Null(Laid(chip).Part.Part.Socket);
    }

    [Fact]
    public void A_chip_in_hand_clicked_on_the_socket_enters_and_leaves_the_Inventory_and_one_Undo_gives_it_back()
    {
        var programmer = Place(Programmer.Data.Id, new PaintPoint(8200, 950));
        var socket = SectionOf(programmer).Socket!;
        var copies = _career.Inventory.Count(At28C256.Data.Id);
        Take(At28C256.Data.Id);
        Assert.NotNull(Workbench.Inventory.InHand);

        socket.PlaceInHand();
        Settle();

        var sent = Assert.IsType<PlaceChipInProgrammer>(_channels.Sent[^1]);
        Assert.Equal((At28C256.Data.Id, programmer), (sent.PartId, sent.ProgrammerId));
        Assert.True(socket.HasChip);
        Assert.Equal("28C256 EEPROM, 32 KiB", socket.ChipName!.Text);
        Assert.Null(Workbench.Inventory.InHand);
        Assert.Equal(copies - 1, _career.Inventory.Count(At28C256.Data.Id));
        Assert.Equal(socket.ChipId, Laid(socket.ChipId!.Value).Part.Part.Id);

        Workbench.Undo();
        Settle();
        Assert.False(socket.HasChip);
        Assert.Equal(copies, _career.Inventory.Count(At28C256.Data.Id));
    }

    [Fact]
    public void With_nothing_in_hand_or_a_wire_the_socket_sends_nothing()
    {
        var socket = SectionOf(Place(Programmer.Data.Id, new PaintPoint(8200, 950))).Socket!;
        var sent = _channels.Sent.Count;

        socket.PlaceInHand();
        Settle();

        Assert.Equal(sent, _channels.Sent.Count);
    }

    [Fact]
    public void A_part_that_is_not_programmable_in_hand_or_dragged_to_the_socket_is_refused_and_nothing_changes()
    {
        var chip = PlaceBoardAndChip();
        var programmer = Place(Programmer.Data.Id, new PaintPoint(8200, 950));
        var socket = SectionOf(programmer).Socket!;
        var copies = _career.Inventory.Count(TestParts.Chip.Id);
        Take(TestParts.Chip.Id);

        socket.PlaceInHand();
        Settle();

        Assert.True(_view.Refusal.IsShown);
        Assert.False(socket.HasChip);
        Assert.Equal(copies, _career.Inventory.Count(TestParts.Chip.Id));

        // A socket that is occupied refuses the next chip, from the hand and from the breadboard alike.
        DragToSocket(chip, SectionOf(programmer));
        Assert.True(socket.HasChip);
        Take(At28C256.Data.Id);
        var inventory = _career.Inventory.Count(At28C256.Data.Id);
        socket.PlaceInHand();
        Settle();
        Assert.Equal(chip, socket.ChipId);
        Assert.Equal(inventory, _career.Inventory.Count(At28C256.Data.Id));
    }

    [Fact]
    public void With_two_programmers_each_section_reads_and_writes_its_own_chip()
    {
        var first = Place(Programmer.Data.Id, new PaintPoint(8200, 950));
        var second = Place(Programmer.Data.Id, new PaintPoint(8200, 3000));
        Assert.Equal(["Programmer 1", "Programmer 2"], Panel.Sections.Select(section => section.Title.Text));

        SectionOf(second).Socket!.WriteChipCommand.Execute(null);
        SectionOf(first).Socket!.ReadChipCommand.Execute(null);

        Assert.Equal(second, Assert.IsType<WriteChipFromEditor>(_channels.Sent[^2]).ProgrammerId);
        Assert.Equal(first, Assert.IsType<ReadChipToEditor>(_channels.Sent[^1]).ProgrammerId);

        // Each socket holds its own chip.
        Take(At28C256.Data.Id);
        SectionOf(second).Socket!.PlaceInHand();
        Settle();
        Assert.False(SectionOf(first).Socket!.HasChip);
        Assert.True(SectionOf(second).Socket!.HasChip);
    }
}
