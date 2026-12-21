using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.Presentation.Tests;

/// <summary>The Shop panel's prices and purchases, and the top bar's money below zero.</summary>
public sealed class ShopTests
{
    private static readonly TechData Start = new(
        "test.start", "test.tech.start", [],
        unlockedParts: [new(TestParts.Wire.Id, Sale: SaleMoment.Unlock), new(TestParts.WideChip.Id, Sale: SaleMoment.Unlock)], source: "start.json");

    private static Localizer NewLocalizer()
    {
        var localizer = new Localizer();
        localizer.AddTable("en", """
            {
              "core.ui.money": "${amount}",
              "core.ui.career.money": "{amount}",
              "test.part.wire": "Jumper wire",
              "test.part.wide-chip": "Wide chip"
            }
            """);
        localizer.AddTable("fr", """{ "core.ui.money": "{amount} $", "test.part.wire": "Fil" }""");
        return localizer;
    }

    private static (ShopViewModel Shop, LoopChannels Channels, LogicLoopSnapshots Snapshots) NewShop(Localizer localizer, Career career)
    {
        var registry = TestParts.Registry();
        var techs = new TechTree([Start], registry);
        var channels = new LoopChannels(registry, career, techs: techs);
        var shop = new ShopViewModel(registry, techs, localizer, new ViewChannels(channels));
        return (shop, channels, new LogicLoopSnapshots(channels));
    }

    [Fact]
    public void Prices_are_written_from_the_money_key_in_English_and_in_French()
    {
        var localizer = NewLocalizer();
        var (shop, _, snapshots) = NewShop(localizer, new Career());

        shop.Update(snapshots.Next().Career);

        Assert.Equal(["Wide chip", "Jumper wire"], shop.Items.Select(item => item.Name.Text));
        Assert.Equal(["$9.00", "$0.05"], shop.Items.Select(item => item.Price.Text));

        localizer.Language = "fr";
        Assert.Equal(["9,00 $", "0,05 $"], shop.Items.Select(item => item.Price.Text));
        Assert.Equal("Fil", shop.Items[1].Name.Text);
    }

    [Fact]
    public void Money_is_written_in_English_and_in_French_below_zero_too()
    {
        var localizer = NewLocalizer();

        Assert.Equal("$1,234.50", localizer.FormatMoney(new Money(123_450)));
        Assert.Equal("-$12.50", localizer.FormatMoney(new Money(-1250)));
        localizer.Language = "fr";
        Assert.Equal("12,50 $", localizer.FormatMoney(new Money(1250)));
        Assert.Equal("-12,50 $", localizer.FormatMoney(new Money(-1250)));
    }

    [Fact]
    public void Buying_a_line_sends_its_quantity_and_the_inventory_and_money_follow()
    {
        var (shop, channels, snapshots) = NewShop(NewLocalizer(), new Career());
        shop.Update(snapshots.Next().Career);
        var wire = shop.Items.Single(item => item.PartId == TestParts.Wire.Id);

        wire.Quantity = 4;
        shop.BuyCommand.Execute(wire);
        var after = snapshots.Next();

        Assert.Equal(new Buy(1, TestParts.Wire.Id, "standard", 4), Assert.Single(channels.Sent));
        Assert.Equal(4, after.Career.Copies(TestParts.Wire.Id));
        Assert.Equal(new Money(-20), after.Career.Money);
    }

    [Fact]
    public void A_quantity_stays_between_one_and_the_most_one_purchase_buys()
    {
        var (shop, _, snapshots) = NewShop(NewLocalizer(), new Career());
        shop.Update(snapshots.Next().Career);
        var wire = shop.Items[1];

        wire.Quantity = 0;
        Assert.Equal(1, wire.Quantity);
        wire.Quantity = 1000;
        Assert.Equal(Shop.MaxQuantity, wire.Quantity);
    }

    [Fact]
    public void Money_below_zero_is_flagged_in_the_top_bar()
    {
        var career = new CareerViewModel(NewLocalizer(), mainMenu: () => { });

        career.Money = new Money(-1250);
        Assert.True(career.IsInDebt);
        Assert.Equal("-$12.50", career.MoneyText.Text);

        career.Money = new Money(0);
        Assert.False(career.IsInDebt);
        Assert.Equal("$0.00", career.MoneyText.Text);
    }

    /// <summary>Snapshots of the loop behind <see cref="LoopChannels"/>, one slice each.</summary>
    private sealed class LogicLoopSnapshots(LoopChannels channels)
    {
        public Snapshot Next()
        {
            channels.RequestSnapshot();
            Assert.True(channels.TryTakeSnapshot(out var snapshot));
            return snapshot;
        }
    }
}
