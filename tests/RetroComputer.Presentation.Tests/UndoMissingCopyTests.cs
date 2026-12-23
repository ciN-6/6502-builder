using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The popup an undo or a redo opens when the copy it needs is gone from the Inventory, against a real logic loop run by
/// hand: what it shows, what buying, refusing and lacking money do, and its translation.
/// </summary>
public sealed class UndoMissingCopyTests
{
    private static readonly PartData Lever = new(
        "test.lever", "test.part.lever", [], new WirePackage(), default,
        grades: [new("basic", "test.grade.basic", new Money(100)), new("pro", "test.grade.pro", new Money(900))],
        isEquipment: true);

    private static readonly TechData Opening = new(
        "test.opening", "test.tech.opening", [],
        successConditions: [new SuccessCondition(NopValidation.ValidationId, "work-units-per-second", 0)],
        unlockedParts: [new UnlockedPart(TestParts.Chip.Id, Sale: SaleMoment.Unlock), new UnlockedPart(Lever.Id, Sale: SaleMoment.Unlock), new UnlockedPart(Lever.Id, "pro", SaleMoment.Completion)],
        source: "test/techs/opening.json");

    /// <summary>Unlocks once <see cref="Opening"/> has succeeded, which completes it: the pro lever goes on sale.</summary>
    private static readonly TechData Following = new(
        "test.following", "test.tech.following", [new SucceededTech(Opening.Id)], source: "test/techs/following.json");

    private const string English = """
        {
          "core.ui.money": "${amount}",
          "core.ui.career.money": "{amount}",
          "core.ui.career.undone": "Undone: {step}",
          "core.ui.career.redone": "Redone: {step}",
          "core.undo.step.place-part": "place {part}",
          "core.undo.step.remove-part": "remove {part}",
          "test.part.lever": "Lever",
          "test.grade.pro": "Pro",
          "core.ui.copy-needed.title": "Missing copy",
          "core.ui.copy-needed.undo-sentence": "Cannot undo: {step}",
          "core.ui.copy-needed.redo-sentence": "Cannot redo: {step}",
          "core.ui.copy-needed.message": "A copy is missing from your Inventory.",
          "core.ui.copy-needed.price": "Price now: {price}",
          "core.ui.copy-needed.buy": "Buy for {price}",
          "core.ui.copy-needed.refuse": "Cancel",
          "core.rejected.part-not-available": "{part} is not for sale yet.",
          "core.rejected.money-not-positive": "A better grade of {part} is bought only out of a positive balance."
        }
        """;

    private const string French = """
        {
          "core.ui.money": "{amount} $",
          "core.ui.copy-needed.title": "Copie manquante",
          "core.ui.copy-needed.redo-sentence": "Impossible de rétablir : {step}",
          "core.ui.copy-needed.buy": "Acheter pour {price}",
          "core.undo.step.place-part": "poser {part}",
          "test.part.lever": "Levier"
        }
        """;

    private readonly Localizer _localizer = new();
    private readonly Career _careerData = TestParts.Career();
    private readonly LoopChannels _channels;
    private readonly CareerViewModel _career;

    public UndoMissingCopyTests()
    {
        var registry = TestParts.Registry();
        registry.Register(Lever);
        _careerData.Inventory.Add(TestParts.Chip.Id);
        _careerData.Inventory.Add(Lever.Id, "basic");
        _careerData.MeetCondition(Opening, Opening.SuccessConditions[0], [new("work-units-per-second", 1)]);
        var techs = new TechTree([Opening, Following], registry, [new NopValidation()]);
        _channels = new LoopChannels(registry, _careerData, techs: techs);
        _localizer.AddTable("en", TestParts.Names);
        _localizer.AddTable("en", English);
        _localizer.AddTable("fr", French);
        _career = new CareerViewModel(_localizer, mainMenu: () => { }, time: new ManualTime(), channels: _channels, parts: registry, techs: techs);
        Frame();
    }

    private void Frame()
    {
        _channels.RequestSnapshot();
        if (_channels.TryTakeSnapshot(out var snapshot))
            _career.OnSnapshot(snapshot);
        while (_channels.TryTakeEvent(out var gameEvent))
            _career.OnEvent(gameEvent);
    }

    /// <summary>A chip placed then undone, its copies then all gone: a redo needs one.</summary>
    private void ChipToRedo()
    {
        _channels.Send(new PlacePart(1, 5, TestParts.Chip.Id, null, default));
        _channels.Send(new Undo(2));
        Frame();
        while (_careerData.Inventory.TryTake(TestParts.Chip.Id, null)) { }
        _career.RedoCommand.Execute(null);
        Frame();
    }

    /// <summary>A pro lever placed and removed, its copy then gone: an undo needs one.</summary>
    private void LeverToUndo(long cents)
    {
        _careerData.Inventory.Add(Lever.Id, "pro");
        _careerData.Money = new Money(cents);
        _channels.Send(new PlacePart(1, 5, Lever.Id, "pro", default));
        _channels.Send(new RemovePart(2, 5));
        Frame();
        Assert.True(_careerData.Inventory.TryTake(Lever.Id, "pro"));
        _career.UndoCommand.Execute(null);
        Frame();
    }

    [Fact]
    public void No_popup_is_open_until_a_copy_is_needed()
    {
        Assert.Null(_career.CopyPopup);
    }

    [Fact]
    public void A_missing_copy_opens_a_popup_that_shows_the_part_its_grade_and_the_price()
    {
        ChipToRedo();

        var popup = Assert.IsType<CopyNeededViewModel>(_career.CopyPopup);
        Assert.Equal("Missing copy", popup.Title.Text);
        Assert.Equal("Cannot redo: place 74HC00", popup.Sentence.Text);
        Assert.Equal("74HC00", popup.Part.Text);
        Assert.Null(popup.Grade);
        Assert.Equal("Price now: $1.00", popup.Price.Text);
        Assert.Equal("Buy for $1.00", popup.BuyLabel.Text);
        Assert.True(popup.CanBuy);
        Assert.Null(popup.Reason);
    }

    [Fact]
    public void The_title_is_the_same_short_text_for_an_undo_and_for_a_redo_and_the_sentence_says_which()
    {
        LeverToUndo(10_000);

        var popup = Assert.IsType<CopyNeededViewModel>(_career.CopyPopup);
        Assert.Equal("Missing copy", popup.Title.Text);
        Assert.Equal("Cannot undo: remove Lever", popup.Sentence.Text);
    }

    [Fact]
    public void A_part_with_grades_shows_the_grade_of_the_step()
    {
        LeverToUndo(10_000);

        var popup = Assert.IsType<CopyNeededViewModel>(_career.CopyPopup);
        Assert.Equal("Lever", popup.Part.Text);
        Assert.Equal("Pro", popup.Grade?.Text);
        Assert.Equal("Price now: $9.00", popup.Price.Text);
    }

    [Fact]
    public void Buying_sends_the_command_again_with_buy_missing_and_closes_the_popup()
    {
        ChipToRedo();
        var before = _channels.Sent.Count;

        _career.CopyPopup!.BuyCommand.Execute(null);
        Frame();

        Assert.IsType<Redo>(_channels.Sent[^1]);
        Assert.Equal(before + 1, _channels.Sent.Count);
        Assert.True(((Redo)_channels.Sent[^1]).BuyMissing);
        Assert.Null(_career.CopyPopup);
        Assert.Equal(new Money(10_000 - 100), _career.Money);
        Assert.Contains(TestParts.Chip.Id, _career.Workbench.Layout.Parts.Select(part => part.Part.Part.PartId));
        Assert.Equal("Redone: place 74HC00", _career.UndoNotice.Text?.Text);
    }

    [Fact]
    public void Refusing_closes_the_popup_sends_nothing_and_keeps_both_stacks()
    {
        ChipToRedo();
        var before = _channels.Sent.Count;
        var summary = _career.CanRedo;

        _career.CopyPopup!.RefuseCommand.Execute(null);
        Frame();

        Assert.Null(_career.CopyPopup);
        Assert.Equal(before, _channels.Sent.Count);
        Assert.Equal(summary, _career.CanRedo);
        Assert.True(_career.CanRedo);
        Assert.Equal(new Money(10_000), _career.Money);
    }

    [Fact]
    public void Without_money_the_buy_button_is_greyed_with_the_reason()
    {
        LeverToUndo(0);

        var popup = Assert.IsType<CopyNeededViewModel>(_career.CopyPopup);
        Assert.False(popup.CanBuy);
        Assert.False(popup.BuyCommand.CanExecute(null));
        Assert.Equal("A better grade of Lever is bought only out of a positive balance.", popup.Reason?.Text);
    }

    [Fact]
    public void A_refusal_key_of_the_logic_thread_greys_the_buy_button_whatever_the_money()
    {
        ChipToRedo();
        var needed = (CopyNeeded)_career.CopyPopup!.Needed with { RefusalKey = RejectionKeys.PartNotAvailable };

        using var popup = new CopyNeededViewModel(needed, TestParts.Chip, _localizer, new Money(10_000), _ => { }, _ => { });

        Assert.False(popup.CanBuy);
        Assert.False(popup.BuyCommand.CanExecute(null));
        Assert.Equal("74HC00 is not for sale yet.", popup.Reason?.Text);
        popup.OnMoney(new Money(50_000));
        Assert.False(popup.CanBuy);
    }

    [Fact]
    public void A_cheaper_copy_of_a_part_can_be_bought_into_debt()
    {
        ChipToRedo();
        _careerData.Money = new Money(-500);
        _channels.Send(new Buy(99, TestParts.Chip.Id, null, 1));
        Frame();
        Assert.True(_career.Money.Cents < 0);

        Assert.True(_career.CopyPopup!.CanBuy);
    }

    [Fact]
    public void The_popup_is_translated_again_when_the_language_changes()
    {
        ChipToRedo();

        _localizer.Language = "fr";

        var popup = _career.CopyPopup!;
        Assert.Equal("Copie manquante", popup.Title.Text);
        Assert.Equal("Impossible de rétablir : poser 74HC00", popup.Sentence.Text);
        Assert.Equal("Acheter pour 1,00 $", popup.BuyLabel.Text);
    }
}
