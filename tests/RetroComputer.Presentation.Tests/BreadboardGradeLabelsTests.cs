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
/// The Breadboard declares two grades, its standard one named like the part: it shows as before ("Breadboard", no grade
/// beside it) wherever the part's name is shown, and the powered one under its own name.
/// </summary>
public sealed class BreadboardGradeLabelsTests
{
    private const string Names = """
        {
          "core.ui.money": "${amount}",
          "core.ui.career.money": "{amount}",
          "core.part.breadboard": "Breadboard",
          "core.part.breadboard.grade.powered": "Powered breadboard",
          "core.ui.copy-needed.title": "Missing copy",
          "core.ui.copy-needed.undo-sentence": "Cannot undo: {step}",
          "core.ui.copy-needed.redo-sentence": "Cannot redo: {step}",
          "core.ui.copy-needed.message": "A copy is missing.",
          "core.ui.copy-needed.price": "Price now: {price}",
          "core.ui.copy-needed.buy": "Buy for {price}",
          "core.ui.copy-needed.refuse": "Cancel",
          "core.undo.step.place-part": "place {part}"
        }
        """;

    private static readonly string Id = Breadboard.Data.Id;

    private static Localizer NewLocalizer()
    {
        var localizer = new Localizer();
        localizer.AddTable("en", TestParts.Names);
        localizer.AddTable("en", Names);
        return localizer;
    }

    private static CopyNeededViewModel Popup(string? grade)
    {
        var step = new UndoStepDescription("core.undo.step.place-part", [EventArgument.Key("part", Breadboard.Data.NameKey)]);
        var needed = new CopyNeeded(UndoDirection.Redo, step, Id, grade, new Money(500));
        return new CopyNeededViewModel(needed, Breadboard.Data, NewLocalizer(), new Money(10_000), _ => { }, _ => { });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("standard")]
    public void A_missing_standard_breadboard_shows_no_grade(string? grade)
    {
        var popup = Popup(grade);

        Assert.Equal("Breadboard", popup.Part.Text);
        Assert.Null(popup.Grade);
    }

    [Fact]
    public void A_missing_powered_breadboard_shows_its_grade_name()
    {
        var popup = Popup(Breadboard.PoweredGradeId);

        Assert.Equal("Breadboard", popup.Part.Text);
        Assert.Equal("Powered breadboard", popup.Grade?.Text);
    }

    [Fact]
    public void The_Shop_lists_the_standard_breadboard_as_Breadboard_and_the_powered_one_under_its_name()
    {
        var start = new TechData(
            "test.start", "test.tech.start", [],
            unlockedParts: [new(Id, PartData.StandardGradeId, SaleMoment.Unlock), new(Id, Breadboard.PoweredGradeId, SaleMoment.Unlock)], source: "start.json");
        var registry = TestParts.Registry();
        var techs = new TechTree([start], registry);
        var channels = new LoopChannels(registry, new Career(), techs: techs);
        var shop = new ShopViewModel(registry, techs, NewLocalizer(), new ViewChannels(channels));
        channels.RequestSnapshot();
        Assert.True(channels.TryTakeSnapshot(out var snapshot));

        shop.Update(snapshot.Career);

        var breadboards = shop.Items.Where(item => item.PartId == Id).ToList();
        Assert.Contains("Breadboard", breadboards.Select(item => item.Name.Text));
        Assert.Contains("Powered breadboard", breadboards.Select(item => item.Name.Text));
    }

    [Fact]
    public void The_Inventory_lists_both_grades_of_the_breadboard_under_their_names()
    {
        var career = TestParts.Career();
        career.Inventory.Add(Id, PartData.StandardGradeId);
        career.Inventory.Add(Id, Breadboard.PoweredGradeId);
        var channels = new LoopChannels(TestParts.Registry(), career);
        var workbench = new WorkbenchViewModel(channels, TestParts.Registry(), NewLocalizer(), _ => { });
        workbench.RequestSnapshot();
        workbench.TryTakeSnapshot(out _);
        workbench.TakeEvents();

        var names = workbench.Inventory.Items.Where(item => item.PartId == Id).Select(item => item.Name.Text).ToList();

        Assert.Equal(["Breadboard", "Powered breadboard"], names);
    }
}
