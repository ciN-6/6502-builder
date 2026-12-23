using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The Shop in the real window, with the core mod and the real logic thread: a new career buys jumper wires, then
/// processors into debt, and the top bar's money turns red.
/// </summary>
public sealed class ShopViewTests : IDisposable
{
    private const string Cpu = "core.w65c02s", Wire = "core.wire";

    private readonly Game.Logic.LogicThread _logic = CurrentApp.StartLogicThread();
    private readonly MainWindow _window;

    public ShopViewTests()
    {
        _window = CurrentApp.CreateMainWindow(_logic);
        _window.Width = 1400;
        _window.Height = 900;
        _window.Show();
    }

    public void Dispose()
    {
        _window.Close();
        _logic.Dispose();
    }

    private CareerViewModel Career => Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);

    private DrawerView Left => Find<DrawerView>(_window, "LeftDrawer");

    [AvaloniaFact]
    public void Buying_wires_from_the_shop_updates_the_inventory_and_the_money_which_turns_red_below_zero()
    {
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Until(() => Career.Announcement.IsShown);
        Assert.Empty(Career.Workbench.Inventory.Items);
        var money = Find<TextBlock>(_window, "Money");
        Assert.Equal("$80.00", money.Text);

        ClickTab("Shop");
        Until(() => Left.GetVisualDescendants().OfType<ShopView>().Any() && Career.Shop.Items.Count == 8);
        Render();
        var shop = Assert.Single(Left.GetVisualDescendants().OfType<ShopView>());
        var lines = shop.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("shop-item")).ToList();
        var offers = lines.Select(line => (Text(line, "name"), Text(line, "price"))).ToList();
        Assert.Equal(8, offers.Count);
        foreach (var offer in new[] { ("Breadboard", "$5.00"), ("5 V power module", "$3.00"), ("W65C02S microprocessor", "$8.00"), ("Jumper wire", "$0.05") })
            Assert.Contains(offer, offers);

        // Three jumper wires, chosen in the line's quantity box.
        var wireIndex = Career.Shop.Items.ToList().FindIndex(item => item.PartId == Wire);
        var wire = lines[wireIndex];
        wire.GetVisualDescendants().OfType<NumericUpDown>().Single().Value = 3;
        Assert.Equal(3, Career.Shop.Items[wireIndex].Quantity);
        Click(_window, wire.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("buy")));
        Until(() => Career.Workbench.Inventory.Items.Any(item => item.PartId == Wire && item.Count == 3));
        Until(() => money.Text == "$79.85");
        Assert.Equal(Brush("AccentBrush"), money.Foreground);

        // Ten processors are more than the career has: the money goes below zero, in red.
        var cpu = lines[Career.Shop.Items.ToList().FindIndex(item => item.PartId == Cpu)];
        cpu.GetVisualDescendants().OfType<NumericUpDown>().Single().Value = 10;
        Click(_window, cpu.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("buy")));
        Until(() => money.Text == "-$0.15");
        Until(() => Career.Workbench.Inventory.Items.Any(item => item.PartId == Cpu && item.Count == 10));
        Render();
        Assert.True(Career.IsInDebt);
        Assert.Equal(Brush("TroubleTextBrush"), money.Foreground);
        Until(() => !Career.Announcement.IsShown && !Career.Refusal.IsShown, seconds: 10);
        Render();
        Screenshots.Save(_window, "shop.png");
    }

    private static string? Text(Border line, string className) =>
        line.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Classes.Contains(className)).Text;

    private static IBrush Brush(string key) => (IBrush)CurrentApp.Resources[key]!;

    private void ClickTab(string title)
    {
        var tab = Left.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("tab") && border.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == title));
        Click(_window, tab);
    }
}
