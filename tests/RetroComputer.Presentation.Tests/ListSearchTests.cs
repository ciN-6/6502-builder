using System.Collections.Immutable;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.Presentation.Tests;

/// <summary>The search field of the Shop and the Inventory: its matching rule, and the lists it filters.</summary>
public sealed class ListSearchTests
{
    [Theory]
    [InlineData("220 res", "Resistor, 220 Ω", true)]
    [InlineData("hc00", "74HC00 quad NAND", true)]
    [InlineData("1k", "Resistor, 1 kΩ", true)]
    [InlineData("RESISTOR", "resistor, 220 Ω", true)]
    [InlineData("res 220", "Resistor, 220 Ω", true)]
    [InlineData("sist", "Resistor, 220 Ω", true)]
    [InlineData("  220   res  ", "Resistor, 220 Ω", true)]
    [InlineData("resistance", "Résistance, 220 Ω", true)]
    [InlineData("RÉSISTANCE", "Resistance", true)]
    [InlineData("1 k", "Resistor, 1kΩ", true)]
    [InlineData("470", "Resistor, 220 Ω", false)]
    [InlineData("resitor", "Resistor, 220 Ω", false)]
    [InlineData("res 470", "Resistor, 220 Ω", false)]
    [InlineData("", "Resistor, 220 Ω", true)]
    [InlineData("   ", "Resistor, 220 Ω", true)]
    public void A_name_matches_when_it_holds_every_word_typed_whatever_the_case_the_accents_and_the_spaces(string typed, string name, bool expected) =>
        Assert.Equal(expected, ListSearch.Matches(typed, name));

    private static Localizer NewLocalizer()
    {
        var localizer = new Localizer();
        localizer.AddTable("en", """
            {
              "core.ui.money": "${amount}",
              "core.ui.shop.empty": "Nothing for sale yet.",
              "core.ui.shop.no-match": "Nothing for sale matches {text}.",
              "core.ui.inventory.no-match": "Nothing in the Inventory matches {text}.",
              "test.part.wire": "Jumper wire",
              "test.part.wide-chip": "W65C02S",
              "test.part.chip": "74HC00",
              "test.part.resistor": "Resistor, 220 Ω",
              "test.part.short-resistor": "Resistor, 1 kΩ"
            }
            """);
        localizer.AddTable("fr", """
            {
              "core.ui.money": "{amount} $",
              "core.ui.shop.no-match": "Rien en vente ne correspond à {text}.",
              "core.ui.inventory.no-match": "Rien dans l'Inventory ne correspond à {text}.",
              "test.part.wire": "Fil de liaison",
              "test.part.resistor": "Résistance de 220 Ω",
              "test.part.chip": "Porte NAND 74HC00"
            }
            """);
        return localizer;
    }

    private static TechData Tech(params string[] partIds) => new(
        "test.start", "test.tech.start", [],
        unlockedParts: [.. partIds.Select(id => new UnlockedPart(id, Sale: SaleMoment.Unlock))], source: "start.json");

    private static (ShopViewModel Shop, LoopChannels Channels, Func<CareerSummary> Next) NewShop(Localizer localizer, params string[] sold)
    {
        var registry = TestParts.Registry();
        var techs = new TechTree([Tech(sold)], registry);
        var channels = new LoopChannels(registry, new Career(), techs: techs);
        var shop = new ShopViewModel(registry, techs, localizer, new ViewChannels(channels));
        return (shop, channels, () =>
        {
            channels.RequestSnapshot();
            Assert.True(channels.TryTakeSnapshot(out var snapshot));
            return snapshot.Career;
        });
    }

    private static CareerSummary Summary(long version, params (string Part, int Count)[] lines) => new(
        version, new Money(0),
        lines.ToImmutableSortedDictionary(line => new PartAtGrade(line.Part, null), line => line.Count),
        ImmutableSortedSet<string>.Empty);

    private static InventoryViewModel NewInventory(Localizer localizer, params (string Part, int Count)[] lines)
    {
        var inventory = new InventoryViewModel(TestParts.Registry(), localizer);
        inventory.Update(Summary(1, lines));
        return inventory;
    }

    private static string[] Names(IEnumerable<ShopItemViewModel> items) => [.. items.Select(item => item.Name.Text)];

    private static string[] Names(IEnumerable<InventoryItemViewModel> items) => [.. items.Select(item => item.Name.Text)];

    [Fact]
    public void The_shop_lists_what_matches_in_its_current_order_while_the_player_types()
    {
        var (shop, _, next) = NewShop(NewLocalizer(), TestParts.Wire.Id, TestParts.WideChip.Id, TestParts.Chip.Id);
        shop.Update(next());
        Assert.Equal(["74HC00", "W65C02S", "Jumper wire"], Names(shop.Search.VisibleItems));

        shop.Search.Text = "c0";
        Assert.Equal(["74HC00", "W65C02S"], Names(shop.Search.VisibleItems));

        shop.Search.Text = "hc00";
        Assert.Equal(["74HC00"], Names(shop.Search.VisibleItems));

        shop.Search.Text = "";
        Assert.Equal(["74HC00", "W65C02S", "Jumper wire"], Names(shop.Search.VisibleItems));
    }

    [Fact]
    public void Text_empty_or_made_of_spaces_shows_the_whole_list_and_the_id_of_a_part_is_not_searched()
    {
        var (shop, _, next) = NewShop(NewLocalizer(), TestParts.Wire.Id, TestParts.Chip.Id);
        shop.Update(next());

        shop.Search.Text = "   ";
        Assert.Equal(2, shop.Search.VisibleItems.Count);
        Assert.False(shop.Search.IsNoMatchShown);

        shop.Search.Text = "test.chip";
        Assert.Empty(shop.Search.VisibleItems);
    }

    [Fact]
    public void With_no_result_each_panel_has_its_own_message_which_quotes_the_text_typed()
    {
        var localizer = NewLocalizer();
        var (shop, _, next) = NewShop(localizer, TestParts.Wire.Id);
        shop.Update(next());
        var inventory = NewInventory(localizer, (TestParts.Wire.Id, 2));

        shop.Search.Text = " zzz ";
        inventory.Search.Text = "qqq";

        Assert.True(shop.Search.IsNoMatchShown);
        Assert.Equal("Nothing for sale matches zzz.", shop.Search.NoMatch.Text);
        Assert.Equal("Nothing in the Inventory matches qqq.", inventory.Search.NoMatch.Text);
        Assert.NotEqual(localizer["core.ui.shop.empty"], shop.Search.NoMatch.Text);

        localizer.Language = "fr";
        Assert.Equal("Rien en vente ne correspond à zzz.", shop.Search.NoMatch.Text);
    }

    [Fact]
    public void The_field_is_hidden_while_the_unfiltered_list_is_empty_and_the_empty_message_stays_the_shops_own()
    {
        var (shop, _, next) = NewShop(NewLocalizer());
        shop.Update(next());
        Assert.False(shop.Search.IsFieldVisible);
        Assert.False(shop.Search.IsNoMatchShown);

        var inventory = NewInventory(NewLocalizer());
        Assert.False(inventory.Search.IsFieldVisible);
        inventory.Update(Summary(2, (TestParts.Wire.Id, 1)));
        Assert.True(inventory.Search.IsFieldVisible);
    }

    [Fact]
    public void Changing_language_during_a_search_filters_again_on_the_new_names()
    {
        var localizer = NewLocalizer();
        var (shop, _, next) = NewShop(localizer, TestParts.Wire.Id, TestParts.Resistor.Id, TestParts.Chip.Id);
        shop.Update(next());
        shop.Search.Text = "resistance";
        Assert.Empty(shop.Search.VisibleItems);

        localizer.Language = "fr";

        Assert.Equal(["Résistance de 220 Ω"], Names(shop.Search.VisibleItems));
        shop.Search.Text = "resistance";
        Assert.Equal(["Résistance de 220 Ω"], Names(shop.Search.VisibleItems));

        localizer.Language = "en";
        Assert.Empty(shop.Search.VisibleItems);
    }

    [Fact]
    public void A_part_put_on_sale_during_a_search_shows_only_if_it_matches_and_a_hidden_quantity_comes_back_intact()
    {
        var localizer = NewLocalizer();
        var registry = TestParts.Registry();
        var techs = new TechTree([Tech(TestParts.Wire.Id)], registry);
        var shop = new ShopViewModel(registry, techs, localizer, new ViewChannels(new LoopChannels(registry, new Career(), techs: techs)));
        var channels = new LoopChannels(registry, new Career(), techs: techs);
        channels.RequestSnapshot();
        Assert.True(channels.TryTakeSnapshot(out var snapshot));
        shop.Update(snapshot.Career);

        var wire = shop.Items.Single();
        wire.Quantity = 7;
        shop.Search.Text = "chip";
        Assert.Empty(shop.Search.VisibleItems);
        shop.Search.Text = "";
        Assert.Same(wire, Assert.Single(shop.Search.VisibleItems));
        Assert.Equal(7, wire.Quantity);
    }

    [Fact]
    public void An_inventory_line_that_enters_during_a_search_shows_only_if_it_matches()
    {
        var localizer = NewLocalizer();
        var inventory = NewInventory(localizer, (TestParts.Wire.Id, 2));
        inventory.Search.Text = "hc00";
        Assert.Empty(inventory.Search.VisibleItems);

        inventory.Update(Summary(2, (TestParts.Wire.Id, 2), (TestParts.Chip.Id, 1), (TestParts.Resistor.Id, 1)));
        Assert.Equal(["74HC00"], Names(inventory.Search.VisibleItems));

        inventory.Update(Summary(3, (TestParts.Wire.Id, 1), (TestParts.Chip.Id, 2)));
        Assert.Equal(["74HC00"], Names(inventory.Search.VisibleItems));
        Assert.Equal(2, inventory.Search.VisibleItems.Single().Count);
    }

    [Fact]
    public void A_part_in_hand_stays_in_hand_when_the_filter_hides_its_line()
    {
        var inventory = NewInventory(NewLocalizer(), (TestParts.Wire.Id, 2), (TestParts.Chip.Id, 1));
        var chip = inventory.Items.Single(item => item.PartId == TestParts.Chip.Id);
        inventory.TakeCommand.Execute(chip);

        inventory.Search.Text = "jumper";

        Assert.Equal(["Jumper wire"], Names(inventory.Search.VisibleItems));
        Assert.Same(chip, inventory.InHand);
        Assert.True(chip.IsInHand);
        Assert.Contains(chip, inventory.Items);
    }

    [Fact]
    public void A_reference_hovered_in_the_instruction_panel_does_not_bring_back_a_filtered_line()
    {
        var inventory = NewInventory(NewLocalizer(), (TestParts.Wire.Id, 2), (TestParts.Chip.Id, 1));
        inventory.Search.Text = "jumper";

        inventory.Highlight(TestParts.Chip.Id);

        Assert.Equal(["Jumper wire"], Names(inventory.Search.VisibleItems));
        Assert.True(inventory.Items.Single(item => item.PartId == TestParts.Chip.Id).IsHighlighted);
    }

    [Fact]
    public void The_two_panels_keep_texts_of_their_own_and_a_purchase_does_not_clear_the_shops()
    {
        var localizer = NewLocalizer();
        var (shop, _, next) = NewShop(localizer, TestParts.Wire.Id, TestParts.Chip.Id);
        shop.Update(next());
        var inventory = NewInventory(localizer, (TestParts.Wire.Id, 2));

        shop.Search.Text = "wire";
        Assert.Equal("", inventory.Search.Text);

        inventory.Search.Text = "hc00";
        Assert.Equal("wire", shop.Search.Text);

        shop.Update(next() with { Version = 99 });
        Assert.Equal("wire", shop.Search.Text);
        Assert.Equal(["Jumper wire"], Names(shop.Search.VisibleItems));
    }
}
