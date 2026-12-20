using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The programmer's gestures and face over a real logic loop: a 28C256 dragged onto the programmer and back, and the
/// face's two buttons.
/// </summary>
public sealed class ProgrammerTests
{
    private readonly Localizer _localizer = new();
    private readonly LoopChannels _channels;
    private readonly List<Message> _refusals = [];
    private readonly WorkbenchViewModel _workbench;
    private readonly ProgrammerFaceViewModel _face;

    public ProgrammerTests()
    {
        _localizer.AddTable("en", """{ "core.part.at28c256": "28C256 EEPROM, 32 KiB", "core.ui.face.programmer.holds": "In the socket: {part}" }""");
        var registry = new PartRegistry();
        registry.Register(Breadboard.Data);
        registry.Register(At28C256.Data);
        registry.Register(Programmer.Data);
        var career = new Career(new Money(10_000));
        career.Inventory.Add(Breadboard.Data.Id);
        career.Inventory.Add(At28C256.Data.Id);
        career.Inventory.Add(Programmer.Data.Id);
        _channels = new LoopChannels(registry, career);
        var channels = ViewChannels.Of(_channels);
        _workbench = new WorkbenchViewModel(channels, registry, _localizer, _refusals.Add);
        _face = new ProgrammerFaceViewModel(channels, _localizer);

        // The breadboard's holes from the origin, the EEPROM with pin 1 on f10, the programmer to its right.
        _workbench.DropPart(Breadboard.Data.Id, new PaintPoint(3100, 850));
        Frame();
        var body = PackageGeometry.Body(At28C256.Data, PackageGeometry.PinOffsets(At28C256.Data));
        _workbench.DropPart(At28C256.Data.Id, Hole("f10") + body.Centre);
        _workbench.DropPart(Programmer.Data.Id, new PaintPoint(8200, 950));
        Frame();
        Assert.Empty(_refusals);
    }

    private LaidPart Rom => _workbench.Layout.Parts.Single(part => part.Part.Part.PartId == At28C256.Data.Id);

    private LaidPart ProgrammerPart => _workbench.Layout.Parts.Single(part => part.Part.Part.PartId == Programmer.Data.Id);

    [Fact]
    public void The_EEPROM_dragged_onto_the_programmer_goes_in_its_socket_and_the_face_names_it()
    {
        Assert.False(_face.HasChip);
        Drag(Rom.Bounds.Centre, ProgrammerPart.Bounds.Centre);
        Frame();

        var sent = Assert.IsType<MoveChipToProgrammer>(_channels.Sent[^1]);
        Assert.Equal((Rom.Part.Part.Id, ProgrammerPart.Part.Part.Id), (sent.ChipId, sent.ProgrammerId));
        Assert.Equal(ProgrammerPart.Part.Part.Id, Rom.Part.Part.Socket);
        Assert.Equal(ProgrammerPart.Origin + new PaintPoint(Programmer.Socket.XMils, Programmer.Socket.YMils), Rom.Origin);
        // In the socket it is drawn over the programmer, and no wire plugs onto its pins.
        Assert.Same(Rom, _workbench.Layout.Parts[^1]);
        Assert.Null(_workbench.Layout.ConnectionAt(Rom.Pins[0]));
        Assert.True(_face.HasChip);
        Assert.Equal(ProgrammerPart.Part.Part.Id, _face.ProgrammerId);
        Assert.Equal("In the socket: 28C256 EEPROM, 32 KiB", _face.Status.Text);
        Assert.Equal("28C256 EEPROM, 32 KiB", _face.ChipName!.Text);
    }

    [Fact]
    public void The_face_s_buttons_send_their_commands_and_the_chip_dragged_back_is_planted_where_it_is_dropped()
    {
        Drag(Rom.Bounds.Centre, ProgrammerPart.Bounds.Centre);
        Frame();

        _face.WriteChipCommand.Execute(null);
        _face.ReadChipCommand.Execute(null);
        Frame();
        Assert.IsType<WriteChipFromEditor>(_channels.Sent[^2]);
        Assert.IsType<ReadChipToEditor>(_channels.Sent[^1]);

        var socketed = Rom;
        Drag(socketed.Bounds.Centre, socketed.Bounds.Centre + (Hole("f20") - socketed.Origin));
        Frame();

        var sent = Assert.IsType<MovePart>(_channels.Sent[^1]);
        Assert.Equal(socketed.Part.Part.Id, sent.PlacedId);
        Assert.Null(Rom.Part.Part.Socket);
        Assert.Equal(Hole("f20"), Rom.Pins[0]);
        Assert.False(_face.HasChip);
        Assert.Empty(_refusals);
    }

    [Fact]
    public void A_chip_grabbed_by_a_hole_it_covers_still_moves_and_let_go_where_it_was_sends_nothing()
    {
        var sent = _channels.Sent.Count;
        var covered = _workbench.Layout.Holes.First(hole => Rom.Bounds.Contains(hole.At)).At;

        Assert.True(_workbench.GrabPart(covered));
        _workbench.MoveGrabbedTo(covered + new PaintPoint(30, 20));
        _workbench.DropGrabbed(covered + new PaintPoint(30, 20));

        Assert.Equal(sent, _channels.Sent.Count);
    }

    private void Drag(PaintPoint from, PaintPoint to)
    {
        Assert.True(_workbench.GrabPart(from));
        _workbench.MoveGrabbedTo(to);
        _workbench.DropGrabbed(to);
    }

    /// <summary>One frame: events, then a snapshot for the workbench and the face.</summary>
    private void Frame()
    {
        _workbench.RequestSnapshot();
        if (_workbench.TryTakeSnapshot(out var snapshot))
            _face.OnSnapshot(snapshot);
        _workbench.TakeEvents();
    }

    private static PaintPoint Hole(string name)
    {
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == name);
        return new PaintPoint(hole.XMils, hole.YMils);
    }
}
