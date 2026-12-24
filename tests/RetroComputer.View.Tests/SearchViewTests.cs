using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The search field of the Shop and of the Inventory in the real window, with the core mod and the real logic thread:
/// placeholder in both languages, filtering as the player types, the focus, Escape and Enter.
/// </summary>
public sealed class SearchViewTests : IDisposable
{
    private const string Cpu = "core.w65c02s", Wire = "core.wire";

    private readonly SteppedLogic _logic = new SteppedLogic();
    private readonly MainWindow _window;

    public SearchViewTests()
    {
        _window = CurrentApp.CreateMainWindow(_logic);
        _window.Width = 1400;
        _window.Height = 900;
        _window.Show();
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        // The menu fading out still takes the keys: wait for it to be gone.
        Until(() => Career.Announcement.IsShown && !_window.GetVisualDescendants().OfType<MainMenuView>().Any());
    }

    public void Dispose()
    {
        CurrentApp.Localizer.Language = "en";
        _window.Close();
        _logic.Dispose();
    }

    private CareerViewModel Career => Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);

    private DrawerView Right => Find<DrawerView>(_window, "RightDrawer");

    private DrawerView Left => Find<DrawerView>(_window, "LeftDrawer");

    private void ClickTab(string title)
    {
        // The Inventory is the tab shown first; a click on the tab already shown would fold the drawer.
        if (title == "Inventory" && Left.GetVisualDescendants().OfType<InventoryView>().Any())
            return;
        var tab = Left.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("tab") && border.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == title));
        Click(_window, tab);
        Render();
    }

    private T Panel<T>() where T : Control => Assert.Single(Left.GetVisualDescendants().OfType<T>());

    private static TextBox Field(Control panel) => panel.GetVisualDescendants().OfType<TextBox>().Single(box => box.Classes.Contains("search"));

    private static List<string?> Lines(Control panel, string itemClass) =>
        [.. panel.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains(itemClass))
            .Select(line => ((dynamic)line.DataContext!).Name.Text as string)];

    private void Type(TextBox field, string text)
    {
        field.Focus();
        Dispatcher.UIThread.RunJobs();
        _window.KeyTextInput(text);
        Render();
    }

    private void Press(Key key, PhysicalKey physical, string? symbol = null)
    {
        _window.KeyPress(key, RawInputModifiers.None, physical, symbol);
        Dispatcher.UIThread.RunJobs();
        Render();
    }

    private IInputElement? Focused => TopLevel.GetTopLevel(_window)!.FocusManager!.GetFocusedElement() as IInputElement;

    private void BuyCpu()
    {
        Buy(Career, Cpu);
        Render();
    }

    [AvaloniaFact]
    public void The_shop_field_shows_its_placeholder_in_both_languages_never_takes_the_focus_and_filters_as_the_player_types()
    {
        ClickTab("Shop");
        Until(() => Career.Shop.Items.Count == 8);
        Render();
        var shop = Panel<ShopView>();
        var field = Field(shop);
        Assert.Equal("Search", field.PlaceholderText);
        Assert.False(field.IsFocused);
        Assert.NotSame(field, Focused);
        Assert.Equal(8, Lines(shop, "shop-item").Count);

        Type(field, "jumper");
        Assert.Equal(["Jumper wire"], Lines(shop, "shop-item"));
        Assert.Equal("jumper", Career.Shop.Search.Text);

        CurrentApp.Localizer.Language = "fr";
        Render();
        Assert.Equal("Rechercher", field.PlaceholderText);
    }

    [AvaloniaFact]
    public void Without_a_result_the_shop_says_so_quoting_the_text_and_the_cross_clears_the_field()
    {
        ClickTab("Shop");
        Until(() => Career.Shop.Items.Count == 8);
        Render();
        var shop = Panel<ShopView>();
        var field = Field(shop);
        Assert.False(Find<TextBlock>(shop, "NoMatch").IsVisible);

        Type(field, "zzz");
        var noMatch = Find<TextBlock>(shop, "NoMatch");
        Assert.True(noMatch.IsVisible);
        Assert.Contains("zzz", noMatch.Text);
        Assert.NotEqual("Nothing for sale yet.", noMatch.Text);
        Assert.False(Find<TextBlock>(shop, "Empty").IsVisible);
        Assert.Empty(Lines(shop, "shop-item"));

        Click(_window, shop.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("clear")));
        Render();
        Assert.Equal("", field.Text);
        Assert.Equal(8, Lines(shop, "shop-item").Count);
    }

    [AvaloniaFact]
    public void Enter_in_the_shop_field_buys_nothing_and_the_text_survives_a_purchase_and_a_change_of_tab()
    {
        ClickTab("Shop");
        Until(() => Career.Shop.Items.Count == 8);
        Render();
        var field = Field(Panel<ShopView>());
        Type(field, "jumper");
        var sent = Career.Money;

        Press(Key.Enter, PhysicalKey.Enter);
        Assert.Equal(sent, Career.Money);
        Assert.Empty(Career.Workbench.Inventory.Items);

        var wire = Career.Shop.Items.Single(item => item.PartId == Wire);
        Career.Shop.BuyCommand.Execute(wire);
        Until(() => Career.Workbench.Inventory.Items.Any(item => item.PartId == Wire));
        Assert.Equal("jumper", Career.Shop.Search.Text);

        ClickTab("Inventory");
        ClickTab("Shop");
        Assert.Equal("jumper", Field(Panel<ShopView>()).Text);
        Assert.Equal("", Career.Workbench.Inventory.Search.Text);
    }

    [AvaloniaFact]
    public void A_part_taken_in_hand_takes_the_focus_from_the_field_R_turns_it_and_two_escapes_empty_the_hand_then_the_search()
    {
        BuyCpu();
        Buy(Career, Wire, 2);
        ClickTab("Inventory");
        var inventory = Panel<InventoryView>();
        var field = Field(inventory);
        Assert.Equal("Search", field.PlaceholderText);
        Type(field, "w65");
        Assert.Same(field, Focused);
        Assert.Equal(["W65C02S microprocessor"], Lines(inventory, "inventory-item"));

        Career.Workbench.Inventory.TakeCommand.Execute(Career.Workbench.Inventory.Items.Single(item => item.PartId == Cpu));
        Render();
        Assert.NotSame(field, Focused);
        var turned = Career.Workbench.HandOrientation;
        _window.KeyPress(Key.R, RawInputModifiers.None, PhysicalKey.R, "r");
        _window.KeyTextInput("r");
        Render();
        Assert.Equal("w65", field.Text);
        Assert.NotEqual(turned, Career.Workbench.HandOrientation);

        // The filter hides the line of the part in hand: the part stays in hand.
        field.Text = "jumper";
        Render();
        Assert.Equal(["Jumper wire"], Lines(inventory, "inventory-item"));
        Assert.Equal(Cpu, Career.Workbench.Inventory.InHand?.PartId);

        // First Escape: the hand. Then, with the focus in the field, the second clears the search.
        Press(Key.Escape, PhysicalKey.Escape);
        Assert.Null(Career.Workbench.Inventory.InHand);
        Assert.Equal("jumper", field.Text);
        field.Focus();
        Dispatcher.UIThread.RunJobs();
        Press(Key.Escape, PhysicalKey.Escape);
        Assert.Equal("", field.Text);
        Assert.Equal(2, Lines(inventory, "inventory-item").Count);
    }

    [AvaloniaFact]
    public void The_inventory_field_is_hidden_while_the_inventory_is_empty_and_has_its_own_message()
    {
        ClickTab("Inventory");
        Assert.False(Panel<InventoryView>().GetVisualDescendants().OfType<SearchBox>().Single().IsVisible);

        Buy(Career, Wire);
        Render();
        var inventory = Panel<InventoryView>();
        Assert.True(inventory.GetVisualDescendants().OfType<SearchBox>().Single().IsVisible);
        Type(Field(inventory), "zzz");
        var noMatch = Find<TextBlock>(inventory, "NoMatch");
        Assert.True(noMatch.IsVisible);
        Assert.Contains("zzz", noMatch.Text);
        Assert.Contains("Inventory", noMatch.Text);
    }

    [AvaloniaFact]
    public void Ctrl_F_in_the_active_Opcode_sheet_selects_its_field_and_Escape_clears_the_search_after_the_hand()
    {
        Click(_window, Right.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("tab") && border.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == "Opcode sheet")));
        Render();
        var sheet = Assert.Single(Right.GetVisualDescendants().OfType<OpcodeSheetView>());
        var field = Field(sheet);
        Assert.False(field.IsFocused);
        Career.OpcodeSheet.Search.Text = "lda";
        Render();

        // The Opcode sheet is the active panel (its tab was clicked).
        _window.KeyPress(Key.F, RawInputModifiers.Control, PhysicalKey.F, "f");
        Dispatcher.UIThread.RunJobs();
        Render();
        Assert.Same(field, Focused);
        Assert.Equal("lda", field.SelectedText);

        Press(Key.Escape, PhysicalKey.Escape);
        Assert.Equal("", field.Text);
        Assert.Equal("", Career.OpcodeSheet.Search.Text);
    }
}
