using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// Ctrl+F (Cmd+F on macOS) in the real window, with the core mod and the real logic thread: it acts on the active panel, the
/// panel the player last clicked, on its background or its tab.
/// </summary>
public sealed class ActivePanelViewTests : IDisposable
{
    private const string Wire = "core.wire";

    private readonly Game.Logic.LogicThread _logic = CurrentApp.StartLogicThread();
    private readonly MainWindow _window;

    public ActivePanelViewTests()
    {
        _window = CurrentApp.CreateMainWindow(_logic);
        _window.Width = 1400;
        _window.Height = 900;
        _window.Show();
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Until(() => Career.Announcement.IsShown);
        Buy(Career, Wire);
        Until(() => Career.Shop.Items.Count == 8);
        Render();
    }

    public void Dispose()
    {
        _window.Close();
        _logic.Dispose();
    }

    private CareerViewModel Career => Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);

    private DrawerView Left => Find<DrawerView>(_window, "LeftDrawer");

    private T Panel<T>() where T : Control => Assert.Single(Left.GetVisualDescendants().OfType<T>());

    private static TextBox Field(Control panel) => panel.GetVisualDescendants().OfType<TextBox>().Single(box => box.Classes.Contains("search"));

    private IInputElement? Focused => TopLevel.GetTopLevel(_window)!.FocusManager!.GetFocusedElement() as IInputElement;

    private void ClickTab(string title)
    {
        var tab = Left.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("tab") && border.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == title));
        Click(_window, tab);
        Render();
    }

    /// <summary>A click on the empty bottom of the left drawer's body, which no control of the panel covers.</summary>
    private void ClickLeftBackground() =>
        Click(_window, Left.TranslatePoint(new Point(Left.Bounds.Width / 2, Left.Bounds.Height - 20), _window)!.Value);

    private void ClickWorkbench()
    {
        var workbench = Find<Control>(_window, "Workbench");
        Click(_window, workbench.TranslatePoint(new Point(workbench.Bounds.Width / 2, workbench.Bounds.Height - 10), _window)!.Value);
    }

    private void Find(RawInputModifiers modifiers = RawInputModifiers.Control)
    {
        _window.KeyPress(Key.F, modifiers, PhysicalKey.F, "f");
        Dispatcher.UIThread.RunJobs();
        Render();
    }

    /// <summary>Types in the field, then leaves the caret at its end with nothing selected, the keyboard staying in it.</summary>
    private static void Prepare(TextBox field, string text)
    {
        field.Text = text;
        field.Focus();
        Dispatcher.UIThread.RunJobs();
        field.SelectionStart = field.SelectionEnd = text.Length;
    }

    private static void AssertEverythingSelected(TextBox field, string text)
    {
        Assert.Equal(text, field.Text);
        Assert.Equal(0, Math.Min(field.SelectionStart, field.SelectionEnd));
        Assert.Equal(text.Length, Math.Max(field.SelectionStart, field.SelectionEnd));
    }

    private static void AssertUntouched(TextBox field, string text)
    {
        Assert.Equal(text, field.Text);
        Assert.Equal(field.SelectionStart, field.SelectionEnd);
    }

    [AvaloniaFact]
    public void After_a_click_on_the_background_of_the_shop_Ctrl_F_puts_the_cursor_in_its_field_with_its_text_selected()
    {
        ClickTab("Shop");
        var shop = Panel<ShopView>();
        var field = Field(shop);
        Prepare(field, "jump");
        Career.Workbench.Inventory.Search.Text = "wire";
        Field(Panel<ShopView>()).Focus();
        // Away from the field, on the empty background of the panel: no focus goes to the panel.
        Assert.Same(field, Focused);
        ClickLeftBackground();
        Assert.Equal(CorePanels.Shop, Career.Drawers.ActivePanel?.Id);

        Find();

        Assert.Same(field, Focused);
        AssertEverythingSelected(field, "jump");
        Assert.Equal("wire", Career.Workbench.Inventory.Search.Text);
    }

    [AvaloniaFact]
    public void The_same_goes_for_the_inventory_and_after_a_click_on_a_tab()
    {
        var inventory = Panel<InventoryView>();
        var inventoryField = Field(inventory);
        Prepare(inventoryField, "wi");
        ClickLeftBackground();

        Find();

        Assert.Same(inventoryField, Focused);
        AssertEverythingSelected(inventoryField, "wi");

        // A click on the Shop's tab makes the Shop the active panel, with no click in its body.
        ClickTab("Shop");
        var shopField = Field(Panel<ShopView>());
        shopField.Text = "jum";
        Find();
        Assert.Same(shopField, Focused);
        AssertEverythingSelected(shopField, "jum");

        ClickTab("Inventory");
        var again = Field(Panel<InventoryView>());
        Find();
        Assert.Same(again, Focused);
        AssertEverythingSelected(again, "wi");
    }

    [AvaloniaFact]
    public void A_hidden_field_does_nothing()
    {
        // With the Shop empty of results nothing hides its field; the Inventory's is hidden while the inventory is empty.
        Career.Workbench.Inventory.Search.Text = "";
        var other = Find<Button>(_window, "UndoButton");
        other.Focus();
        Dispatcher.UIThread.RunJobs();
        var box = Panel<InventoryView>().GetVisualDescendants().OfType<SearchBox>().Single();
        Assert.True(box.IsVisible);
        box.IsVisible = false;
        ClickLeftBackground();
        var before = Focused;

        Find();

        Assert.Same(before, Focused);
    }

    [AvaloniaFact]
    public void After_a_click_on_the_workbench_or_in_a_panel_without_a_search_Ctrl_F_does_nothing()
    {
        ClickTab("Shop");
        var field = Field(Panel<ShopView>());
        Prepare(field, "jump");

        ClickWorkbench();
        Assert.Null(Career.Drawers.ActivePanel);
        Find();
        AssertUntouched(field, "jump");

        // The Datasheet has nothing to search.
        Career.Drawers.OpenPanel(CorePanels.Datasheet);
        Render();
        var right = Find<DrawerView>(_window, "RightDrawer");
        Click(_window, right.TranslatePoint(new Point(right.Bounds.Width / 2, right.Bounds.Height - 20), _window)!.Value);
        Assert.Equal(CorePanels.Datasheet, Career.Drawers.ActivePanel?.Id);
        field.SelectionStart = field.SelectionEnd = 2;
        Find();
        Assert.Equal(2, field.SelectionStart);
        Assert.Equal(2, field.SelectionEnd);
    }

    [AvaloniaFact]
    public void Cmd_F_does_the_same_as_Ctrl_F()
    {
        ClickTab("Shop");
        var field = Field(Panel<ShopView>());
        Prepare(field, "jump");
        ClickLeftBackground();

        Find(RawInputModifiers.Meta);

        Assert.Same(field, Focused);
        AssertEverythingSelected(field, "jump");
    }

    [AvaloniaFact]
    public void A_modal_window_open_lets_no_Ctrl_F_through()
    {
        ClickTab("Shop");
        var field = Field(Panel<ShopView>());
        Prepare(field, "jump");
        ClickLeftBackground();
        Career.OnEvent(new CopyNeeded(
            UndoDirection.Undo, new UndoStepDescription(UndoKeys.PlacePart, [EventArgument.Key("part", "core.part.kind.wire")]),
            Wire, null, new Money(100)));
        Dispatcher.UIThread.RunJobs();
        Render();
        Assert.True(Find<Border>(_window, "CopyPopup").IsVisible);

        Find();
        Find(RawInputModifiers.Meta);

        AssertUntouched(field, "jump");
    }
}
