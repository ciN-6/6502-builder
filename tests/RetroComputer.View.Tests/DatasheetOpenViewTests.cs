using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Modding;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.View.Screens;
using RetroComputer.View.Workbenches;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The context menu "Datasheet" of a part, in the real window with the core mod and the real logic thread, wherever a part
/// appears: in the Inventory, in the Shop, placed on the workbench. (In a reference of an Explanation:
/// <see cref="InstructionPanelViewTests"/>.) Each opens the part's Datasheet panel, its drawer expanded and its tab active.
/// </summary>
public sealed class DatasheetOpenViewTests : IDisposable
{
    private const string Cpu = "core.w65c02s", Breadboard = "core.breadboard";

    private readonly SteppedLogic _logic = new SteppedLogic();
    private readonly MainWindow _window;

    public DatasheetOpenViewTests()
    {
        _window = CurrentApp.CreateMainWindow(_logic);
        _window.Width = 1400;
        _window.Height = 900;
        _window.Show();
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Buy(Career, Cpu);
        Buy(Career, Breadboard);
        Render();
    }

    public void Dispose()
    {
        _window.Close();
        _logic.Dispose();
    }

    private CareerViewModel Career => Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);

    private void FoldDatasheetAway()
    {
        Career.Drawers.OpenPanel(CorePanels.TechTree);
        Career.Drawers.Right.IsOpen = false;
        Assert.Empty(Career.Drawers.OpenDatasheets);
    }

    private void AssertDatasheetOpenOn(string partId)
    {
        Assert.Equal([partId], Career.Drawers.OpenDatasheets);
        Assert.True(Career.Drawers.Right.IsOpen);
        Assert.Equal(CorePanels.DatasheetOf(partId), Career.Drawers.Right.ActiveTab?.Id);
        Assert.Equal(partId, Assert.IsType<DatasheetViewModel>(Career.Drawers.Right.ActiveTab!.Content).PartId);
    }

    /// <summary>Right clicks the control and invokes the "Datasheet" item of the menu it opens.</summary>
    private void ChooseDatasheet(Control line)
    {
        var at = Centre(_window, line);
        _window.MouseDown(at, MouseButton.Right);
        _window.MouseUp(at, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        Assert.True(line.ContextMenu!.IsOpen);
        Invoke(line.ContextMenu);
    }

    private static void Invoke(ContextMenu menu)
    {
        var item = Assert.Single(menu.Items.OfType<MenuItem>());
        Assert.Equal("Datasheet", item.Header);
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void In_the_Inventory_a_part_has_a_Datasheet_menu_that_opens_the_panel_on_it()
    {
        FoldDatasheetAway();
        var line = _window.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("inventory-item") && border.DataContext is InventoryItemViewModel { PartId: Cpu });

        ChooseDatasheet(line);

        AssertDatasheetOpenOn(Cpu);
    }

    [AvaloniaFact]
    public void In_the_Shop_a_part_has_a_Datasheet_menu_that_opens_the_panel_on_it()
    {
        var left = Find<DrawerView>(_window, "LeftDrawer");
        var tab = left.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("tab") && border.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == "Shop"));
        Click(_window, tab);
        Until(() => left.GetVisualDescendants().OfType<ShopView>().Any() && Career.Shop.Items.Any(item => item.PartId == Cpu));
        Render();
        FoldDatasheetAway();
        var line = _window.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("shop-item") && border.DataContext is ShopItemViewModel { PartId: Cpu });

        ChooseDatasheet(line);

        AssertDatasheetOpenOn(Cpu);
    }

    [AvaloniaFact]
    public void On_the_workbench_a_right_click_on_a_part_opens_a_Datasheet_menu_where_Shift_and_a_right_click_remove_it()
    {
        var workbench = Career.Workbench;
        workbench.DropPart(Breadboard, new PaintPoint(3100, 850));
        Until(() => workbench.Layout.Parts.Count == 1);
        Click(_window, Find<Button>(_window, "ZoomToFitButton"));
        Render();
        FoldDatasheetAway();
        var view = Find<WorkbenchView>(_window, "Workbench");
        var board = workbench.Layout.Parts.Single();
        var at = _window.TranslatePoint(default, _window)!.Value;
        var onScreen = Find<Control>(view, "Viewport").TranslatePoint(
            new Point(workbench.PanX + board.Bounds.Centre.X * workbench.Zoom * WorkbenchViewModel.PixelsPerMil, workbench.PanY + board.Bounds.Centre.Y * workbench.Zoom * WorkbenchViewModel.PixelsPerMil),
            _window)!.Value;

        _window.MouseDown(onScreen, MouseButton.Right);
        _window.MouseUp(onScreen, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        // "Rename" comes first, before "Datasheet".
        Assert.Equal(["Rename", "Datasheet"], view.PartMenu!.Items.OfType<MenuItem>().Select(item => (string?)item.Header));
        var datasheet = view.PartMenu.Items.OfType<MenuItem>().Single(item => item.Classes.Contains("datasheet"));
        datasheet.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Single(workbench.Layout.Parts);
        AssertDatasheetOpenOn(Breadboard);
    }
}
