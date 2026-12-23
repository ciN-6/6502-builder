using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The <b>Name</b> a player gives a placed part, over a real logic loop run by hand: the gestures' view model, what the
/// workbench and the Control panel show, and the messages that say the part. The Name is raw, the model's name translated.
/// </summary>
public sealed class PartNameTests
{
    private const string English = """
        {
          "core.part.push-button": "Push button",
          "core.part.led": "LED",
          "core.part.w65c02s": "W65C02S microprocessor",
          "core.part.at28c256": "28C256 EEPROM",
          "core.part.programmer": "Programmer",
          "core.ui.controls.numbered": "{part} {number}",
          "core.ui.part.named": "{name} ({model})",
          "core.ui.part.name": "{name}",
          "core.ui.career.part-burnt-out": "Burnt out: {part}, too much current",
          "core.ui.career.undo": "Undo: {step} ({shortcut})",
          "core.undo.step.move-part": "move {part}",
          "core.undo.step.remove-part": "remove {part}",
          "core.rejected.part-not-free": "Take off what is plugged into {part} first."
        }
        """;

    private const string French = """
        {
          "core.part.push-button": "Bouton-poussoir",
          "core.ui.career.part-burnt-out": "Grillé : {part}, trop de courant",
          "core.ui.career.undo": "Annuler : {step} ({shortcut})",
          "core.undo.step.move-part": "déplacer {part}"
        }
        """;

    private readonly Localizer _localizer = new();
    private readonly LoopChannels _channels;
    private readonly CareerViewModel _career;

    public PartNameTests()
    {
        _localizer.AddTable("en", English);
        _localizer.AddTable("fr", French);
        var registry = TestParts.Registry();
        registry.Register(PushButton.Data);
        registry.Register(Led.Data);
        registry.Register(At28C256.Data);
        registry.Register(Programmer.Data);
        registry.Register(Breadboard.Data);
        var career = new Career(new Money(100_000));
        career.Inventory.Add(PushButton.Data.Id, 3);
        career.Inventory.Add(Led.Data.Id, 2);
        career.Inventory.Add(At28C256.Data.Id, 2);
        career.Inventory.Add(Programmer.Data.Id);
        career.Inventory.Add(Breadboard.Data.Id);
        _channels = new LoopChannels(registry, career);
        _career = new CareerViewModel(_localizer, mainMenu: () => { }, time: new ManualTime(), channels: _channels, parts: registry);
        Frame();
    }

    private WorkbenchViewModel Workbench => _career.Workbench;

    private ControlPanelViewModel Panel => _career.ControlPanel;

    private void Frame()
    {
        _channels.RequestSnapshot();
        if (_channels.TryTakeSnapshot(out var snapshot))
            _career.OnSnapshot(snapshot);
        while (_channels.TryTakeEvent(out var gameEvent))
            _career.OnEvent(gameEvent);
    }

    private void Settle()
    {
        Frame();
        Frame();
    }

    private int Place(string partId, double x = 0, double y = 0)
    {
        var before = Workbench.Layout.Parts.Select(part => part.Part.Part.Id).ToHashSet();
        Workbench.DropPart(partId, new PaintPoint(x == 0 ? 300 + 1500 * before.Count : x, y == 0 ? 6000 : y));
        Settle();
        return Workbench.Layout.Parts.Select(part => part.Part.Part.Id).Single(id => !before.Contains(id));
    }

    /// <summary>The whole gesture on the workbench: begin, type, Enter.</summary>
    private void Rename(int placedId, string typed)
    {
        Assert.True(Workbench.BeginRename(placedId));
        Workbench.Renaming!.Text = typed;
        Workbench.CommitRename();
        Settle();
    }

    private string? NameOf(int placedId) => Workbench.Layout.Part(placedId)!.Part.Part.Name;

    private IEnumerable<string> Titles => Panel.Sections.Select(section => section.Title.Text);

    [Fact]
    public void Beginning_a_rename_holds_the_name_the_part_has_and_Enter_gives_the_one_typed()
    {
        var button = Place(PushButton.Data.Id);
        Assert.Null(Workbench.Renaming);

        Assert.True(Workbench.BeginRename(button));
        Assert.Equal((button, "", 24), (Workbench.Renaming!.PlacedId, Workbench.Renaming.Text, Workbench.Renaming.MaxLength));
        Workbench.Renaming.Text = "  Reset ";
        Workbench.CommitRename();
        Settle();

        Assert.Null(Workbench.Renaming);
        Assert.Equal(new RenamePart(_channels.Sent.OfType<RenamePart>().Single().Id, button, "Reset"), _channels.Sent.OfType<RenamePart>().Single());
        Assert.Equal("Reset", NameOf(button));
        Workbench.BeginRename(button);
        Assert.Equal("Reset", Workbench.Renaming!.Text);
    }

    [Fact]
    public void Escape_changes_nothing_and_sends_nothing()
    {
        var button = Place(PushButton.Data.Id);
        Rename(button, "Reset");
        var sent = _channels.Sent.Count;

        Workbench.BeginRename(button);
        Workbench.Renaming!.Text = "Something else";
        Workbench.CancelRename();
        Settle();

        Assert.Null(Workbench.Renaming);
        Assert.Equal(sent, _channels.Sent.Count);
        Assert.Equal("Reset", NameOf(button));
    }

    [Fact]
    public void An_empty_field_gives_the_model_s_name_back_and_a_name_left_as_it_was_sends_nothing()
    {
        var button = Place(PushButton.Data.Id);
        Rename(button, "Reset");
        var sent = _channels.Sent.Count;

        Workbench.BeginRename(button);
        Workbench.CommitRename();
        Assert.Equal(sent, _channels.Sent.Count);

        Rename(button, "   ");

        Assert.Null(NameOf(button));
        Assert.Equal("Push button", Panel.Sections.Single().Title.Text);
    }

    [Fact]
    public void A_wire_a_part_that_is_not_there_and_a_ghost_part_cannot_be_renamed()
    {
        Assert.False(Workbench.BeginRename(99));
        Assert.Null(Workbench.Renaming);
    }

    [Fact]
    public void F2_and_the_context_menu_begin_the_rename_of_the_part_selected_or_under_the_pointer()
    {
        var button = Place(PushButton.Data.Id);
        var led = Place(Led.Data.Id);

        Assert.False(Workbench.BeginRenameSelected());
        Workbench.Select(Workbench.Layout.Part(button)!.Bounds.Centre);
        Assert.True(Workbench.BeginRenameSelected());
        Assert.Equal(button, Workbench.Renaming!.PlacedId);
        Workbench.CancelRename();

        Assert.True(Workbench.BeginRenameAt(Workbench.Layout.Part(led)!.Bounds.Centre));
        Assert.Equal(led, Workbench.Renaming!.PlacedId);
        Assert.False(Workbench.BeginRenameAt(new PaintPoint(-9000, -9000)));
    }

    [Fact]
    public void A_part_removed_while_its_name_is_typed_drops_the_field()
    {
        var button = Place(PushButton.Data.Id);
        Workbench.BeginRename(button);

        Workbench.RemoveAt(Workbench.Layout.Part(button)!.Bounds.Centre);
        Settle();

        Assert.Null(Workbench.Renaming);
    }

    [Fact]
    public void Renaming_is_no_undo_step()
    {
        var button = Place(PushButton.Data.Id);
        Workbench.Undo();
        Settle();
        Workbench.Redo();
        Settle();
        var canUndo = _career.CanUndo;
        var tip = _career.UndoTip.Text;

        Rename(button, "Reset");

        Assert.Equal((canUndo, tip, false), (_career.CanUndo, _career.UndoTip.Text, _career.CanRedo));
    }

    // ---- The Control panel. ----

    [Fact]
    public void A_named_section_is_titled_by_the_name_alone_and_of_two_push_buttons_the_unnamed_one_loses_its_number()
    {
        var first = Place(PushButton.Data.Id);
        Place(PushButton.Data.Id);
        Assert.Equal(["Push button 1", "Push button 2"], Titles);

        Rename(first, "Reset");

        Assert.Equal(["Reset", "Push button"], Titles);
    }

    [Fact]
    public void Only_the_unnamed_copies_are_numbered_and_only_when_there_are_several()
    {
        var first = Place(PushButton.Data.Id);
        var second = Place(PushButton.Data.Id);
        var third = Place(PushButton.Data.Id);

        Rename(second, "Reset");
        Assert.Equal(["Push button 1", "Reset", "Push button 2"], Titles);

        Rename(third, "Run");
        Assert.Equal(["Push button", "Reset", "Run"], Titles);

        Rename(first, "Reset");
        Assert.Equal(["Reset", "Reset", "Run"], Titles);

        Rename(second, "");
        Assert.Equal(["Reset", "Push button", "Run"], Titles);
    }

    [Fact]
    public void A_name_given_from_the_workbench_or_from_the_title_shows_at_once_in_both_places()
    {
        var button = Place(PushButton.Data.Id);
        var section = Panel.Sections.Single();

        section.BeginRename();
        Assert.Same(Workbench.Renaming, section.Renaming);
        Assert.Equal(RenameOrigin.ControlPanel, Workbench.Renaming!.Origin);
        section.Renaming!.Text = "Reset";
        section.CommitRename();
        Settle();

        Assert.Null(section.Renaming);
        Assert.Equal("Reset", section.Title.Text);
        Assert.Equal("Reset", NameOf(button));

        Rename(button, "Run");
        Assert.Equal("Run", section.Title.Text);
    }

    [Fact]
    public void A_field_begun_on_the_workbench_is_not_the_section_s()
    {
        var button = Place(PushButton.Data.Id);

        Workbench.BeginRename(button);

        Assert.Null(Panel.Sections.Single().Renaming);
    }

    [Fact]
    public void The_programmer_s_section_takes_its_name_and_so_does_the_chip_in_its_socket()
    {
        Place(Breadboard.Data.Id, 3100, 850);
        var body = PackageGeometry.Body(At28C256.Data, PackageGeometry.PinOffsets(At28C256.Data));
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == "f10");
        var chip = Place(At28C256.Data.Id, hole.XMils + body.Centre.X, hole.YMils + body.Centre.Y);
        var programmer = Place(Programmer.Data.Id, 8200, 950);
        var section = Panel.Sections.Single(section => section.PlacedId == programmer);
        Rename(programmer, "Burner");
        Rename(chip, "Boot ROM");
        Assert.Equal("Burner", section.Title.Text);

        Assert.True(Workbench.GrabPart(Workbench.Layout.Part(chip)!.Bounds.Centre));
        Workbench.MoveGrabbedTo(Workbench.Layout.Part(chip)!.Bounds.Centre + new PaintPoint(40, 40));
        Workbench.DropGrabbedOnSocket(programmer);
        Settle();

        Assert.Equal(programmer, Workbench.Layout.Part(chip)!.Part.Part.Socket);
        Assert.Equal("Boot ROM", NameOf(chip));
        Assert.Equal("Boot ROM", section.Socket!.ChipName!.Text);
        Assert.Equal("Boot ROM", section.Socket.Status.Text);

        Rename(chip, "");
        Assert.Equal("28C256 EEPROM", section.Socket.ChipName!.Text);
    }

    [Fact]
    public void Changing_language_translates_the_model_s_name_and_never_the_player_s()
    {
        var first = Place(PushButton.Data.Id);
        Place(PushButton.Data.Id);
        Rename(first, "Reset");
        var named = Panel.Sections[0].Title;
        var other = Panel.Sections[1].Title;

        _localizer.Language = "fr";

        Assert.Equal(("Reset", "Bouton-poussoir"), (named.Text, other.Text));
    }

    // ---- Messages. ----

    [Fact]
    public void A_named_part_that_burns_out_is_announced_with_its_name_and_its_model_in_each_language()
    {
        var button = Place(PushButton.Data.Id);
        Rename(button, "Reset");

        _career.OnPartBurntOut(new PartBurntOut(0, button, PushButton.Data.Id, PushButton.Data.NameKey, 0, null, "Reset"));
        Assert.Equal("Burnt out: Reset (Push button), too much current", _career.Announcement.Text?.Text);

        _localizer.Language = "fr";
        Assert.Equal("Grillé : Reset (Bouton-poussoir), trop de courant", _career.Announcement.Text?.Text);
    }

    [Fact]
    public void An_unnamed_part_that_burns_out_is_announced_as_before()
    {
        var button = Place(PushButton.Data.Id);

        _career.OnPartBurntOut(new PartBurntOut(0, button, PushButton.Data.Id, PushButton.Data.NameKey, 0, null));

        Assert.Equal("Burnt out: Push button, too much current", _career.Announcement.Text?.Text);
    }

    [Fact]
    public void The_undo_tip_says_a_named_part_with_its_name_and_its_model_in_each_language()
    {
        var button = Place(PushButton.Data.Id);
        Rename(button, "Reset");
        var from = Workbench.Layout.Part(button)!.Bounds.Centre;
        Assert.True(Workbench.GrabPart(from));
        Workbench.MoveGrabbedTo(from + new PaintPoint(500, 500));
        Workbench.DropGrabbed(from + new PaintPoint(500, 500));
        Settle();

        Assert.StartsWith("Undo: move Reset (Push button) (", _career.UndoTip.Text);
        _localizer.Language = "fr";
        Assert.StartsWith("Annuler : déplacer Reset (Bouton-poussoir) (", _career.UndoTip.Text);
    }

    [Fact]
    public void A_message_of_the_logic_thread_names_a_part_by_the_name_beside_the_model()
    {
        // A refusal about a named part, as the logic thread tells it.
        var message = PartCalled.Of("core.rejected.part-not-free", [EventArgument.Key("part", "core.part.push-button"), EventArgument.PlayerName("Reset")]);

        Assert.Equal("Take off what is plugged into Reset (Push button) first.", new MessageText(_localizer, message).Text);
        Assert.Equal(
            "Take off what is plugged into Push button first.",
            new MessageText(_localizer, PartCalled.Of("core.rejected.part-not-free", [EventArgument.Key("part", "core.part.push-button")])).Text);
    }

    // ---- The workbench. ----

    private static string[] TextsOf(Action<RecordingPainter> draw, IReadOnlyList<PaintPoint> pins)
    {
        var painter = new RecordingPainter(pins);
        draw(painter);
        return [.. painter.Calls.OfType<TextCall>().Select(call => call.Text.Text)];
    }

    [Fact]
    public void A_chip_named_writes_its_name_in_place_of_the_model_s_once_legible_and_an_unnamed_one_writes_the_model_s()
    {
        var pins = PackageGeometry.PinOffsets(At28C256.Data);
        var painter = new RecordingPainter(pins);
        var carried = PackagePainter.Draw(painter, At28C256.Data, name: "Boot ROM", zoom: 100);
        var plain = new RecordingPainter(pins);
        var carriedPlain = PackagePainter.Draw(plain, At28C256.Data, zoom: 100);

        Assert.True(carried);
        Assert.False(carriedPlain);
        Assert.Equal(PaintText.Raw("Boot ROM"), Assert.Single(painter.Calls.OfType<TextCall>()).Text);
        Assert.Equal(PaintText.Translated(At28C256.Data.NameKey), Assert.Single(plain.Calls.OfType<TextCall>()).Text);
    }

    [Fact]
    public void A_name_follows_the_pin_names_threshold_and_is_drawn_only_from_it()
    {
        var pins = PackageGeometry.PinOffsets(At28C256.Data);
        var body = PackageGeometry.Body(At28C256.Data, pins);
        var size = Math.Min(80, body.Height * 0.42);
        size = Math.Min(size, body.Width * 0.9 / (0.62 * "Boot ROM".Length));
        var threshold = PinLabels.MinimumPixels / (size * WorkbenchViewModel.PixelsPerMil);

        var below = new RecordingPainter(pins);
        PackagePainter.Draw(below, At28C256.Data, name: "Boot ROM", zoom: threshold * 0.99);
        var at = new RecordingPainter(pins);
        PackagePainter.Draw(at, At28C256.Data, name: "Boot ROM", zoom: threshold);

        Assert.Empty(below.Calls.OfType<TextCall>());
        Assert.Equal(PaintText.Raw("Boot ROM"), Assert.Single(at.Calls.OfType<TextCall>()).Text);
    }

    [Fact]
    public void A_long_name_is_made_to_fit_inside_the_chip_s_body()
    {
        var pins = PackageGeometry.PinOffsets(Hc00.Data);
        var body = PackageGeometry.Body(Hc00.Data, pins);
        var painter = new RecordingPainter(pins);

        PackagePainter.Draw(painter, Hc00.Data, name: new string('W', 24), zoom: 100);

        var text = Assert.Single(painter.Calls.OfType<TextCall>());
        Assert.True(text.Size * 0.62 * 24 <= body.Width, "The name runs out of the chip.");
    }

    private WorkbenchLayout LayoutWith(params (int Id, string? Name)[] named)
    {
        foreach (var (id, name) in named)
            Rename(id, name ?? "");
        return Workbench.Layout;
    }

    /// <summary>The whole build drawn, and every text of it that is not a pin's name or a model's: the Names written beside parts.</summary>
    private static List<TextCall> LabelsDrawn(WorkbenchLayout layout, double zoom)
    {
        var painter = new RecordingPainter([]);
        new BuildPainter(new ViewLog()).Draw(painter, layout, zoom);
        return [.. painter.Calls.OfType<TextCall>().Where(call => call.Text.Text is "Power" or "Boot")];
    }

    [Fact]
    public void A_named_LED_has_a_label_beside_it_and_an_unnamed_one_has_none_at_the_pin_labels_threshold()
    {
        var named = Place(Led.Data.Id);
        var unnamed = Place(Led.Data.Id);
        var layout = LayoutWith((named, "Power"));
        var zoom = PinLabels.MinimumPixels / (NameLabel.SizeMils * WorkbenchViewModel.PixelsPerMil);

        var below = LabelsDrawn(layout, zoom * 0.99);
        var at = LabelsDrawn(layout, zoom);

        Assert.Empty(below);
        var label = Assert.Single(at);
        Assert.Equal(PaintText.Raw("Power"), label.Text);
        var bounds = layout.Part(named)!.Bounds;
        Assert.Equal(bounds.Centre.X, label.At.X, 3);
        Assert.True(label.At.Y > bounds.Bottom);
        Assert.NotEqual(named, unnamed);
    }

    [Fact]
    public void A_named_chip_in_a_build_has_its_name_in_place_of_what_its_own_drawing_writes_and_no_label_beside_it()
    {
        var chip = Place(At28C256.Data.Id);
        var before = new RecordingPainter([]);
        new BuildPainter(new ViewLog()).Draw(before, Workbench.Layout, 100);
        var marking = Assert.Single(before.Calls.OfType<TextCall>(), call => call.Text == PaintText.Raw("AT28C256"));
        Assert.Contains(before.Calls.OfType<TextCall>(), call => call.Text == PaintText.Raw("15PU"));

        var layout = LayoutWith((chip, "Boot"));
        var after = new RecordingPainter([]);
        new BuildPainter(new ViewLog()).Draw(after, layout, 100);

        var name = Assert.Single(after.Calls.OfType<TextCall>(), call => call.Text == PaintText.Raw("Boot"));
        Assert.Equal(marking.At.X, name.At.X);
        Assert.DoesNotContain(after.Calls.OfType<TextCall>(), call => call.Text == PaintText.Raw("AT28C256") || call.Text == PaintText.Raw("15PU"));
    }

    [Fact]
    public void A_named_chip_too_small_on_screen_writes_nothing_where_its_marking_was()
    {
        var chip = Place(At28C256.Data.Id);
        var layout = LayoutWith((chip, "Boot"));
        var painter = new RecordingPainter([]);

        new BuildPainter(new ViewLog()).Draw(painter, layout, zoom: 0.01);

        Assert.DoesNotContain(painter.Calls.OfType<TextCall>(), call => call.Text == PaintText.Raw("Boot") || call.Text == PaintText.Raw("AT28C256"));
    }
}
