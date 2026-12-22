using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game.Drawers;
using RetroComputer.Game.Persistence;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// Ctrl+F with the Assembly in front in the Editor, on the reference build of <em>A ROM full of instructions</em>: it opens
/// the search AvaloniaEdit provides, leaves the Shop beside it alone, and does nothing on the hex tab.
/// </summary>
public sealed class ActivePanelAssemblyViewTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void In_the_Assembly_with_the_Shop_beside_it_Ctrl_F_opens_the_Assembly_search_and_leaves_the_Shop_alone()
    {
        var data = new DataFolder(_folder);
        AssemblyViewTests.CopyReference(data);
        using var logic = CurrentApp.StartLogicThread(data);
        var window = CurrentApp.CreateMainWindow(logic, data);
        window.Width = 1600;
        window.Height = 1000;
        window.Show();
        Click(window, Find<Button>(window, "ContinueButton"));
        Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
        Until(() => career.Editor.IsAssemblyOpen && career.Editor.ShowsAssembly, seconds: 10);

        // The Assembly on the left, the Shop on the right, both on screen.
        career.Drawers.MovePanel(CorePanels.Editor, DrawerSide.Left);
        career.Drawers.OpenPanel(CorePanels.Editor);
        career.Drawers.MovePanel(CorePanels.Shop, DrawerSide.Right);
        career.Drawers.OpenPanel(CorePanels.Shop);
        Render();
        var left = Find<DrawerView>(window, "LeftDrawer");
        var right = Find<DrawerView>(window, "RightDrawer");
        Until(() => left.GetVisualDescendants().OfType<AssemblyView>().Any(view => view.IsEffectivelyVisible));
        Until(() => right.GetVisualDescendants().OfType<ShopView>().Any());
        var assembly = left.GetVisualDescendants().OfType<AssemblyView>().Single();
        var source = Find<AvaloniaEdit.TextEditor>(assembly, "Source");
        var shopField = right.GetVisualDescendants().OfType<TextBox>().Single(box => box.Classes.Contains("search"));
        shopField.Text = "jump";
        shopField.SelectionStart = shopField.SelectionEnd = 4;
        var search = () => assembly.Search;
        Assert.False(search().IsOpened);

        void Find()
        {
            window.KeyPress(Key.F, RawInputModifiers.Control, PhysicalKey.F, "f");
            Dispatcher.UIThread.RunJobs();
            Render();
        }

        // A click in the source makes the Editor the active panel.
        Click(window, source);
        Assert.Equal(CorePanels.Editor, career.Drawers.ActivePanel?.Id);
        Find();
        Assert.True(search().IsOpened);
        Assert.Equal("jump", shopField.Text);
        Assert.Equal(shopField.SelectionStart, shopField.SelectionEnd);
        Assert.False(shopField.IsFocused);

        // On the hex tab the Editor has nothing to search.
        search().Close();
        career.Editor.ShowHexCommand.Execute(null);
        Render();
        Click(window, left.TranslatePoint(new Point(left.Bounds.Width / 2, left.Bounds.Height - 20), window)!.Value);
        Assert.Equal(CorePanels.Editor, career.Drawers.ActivePanel?.Id);
        Find();
        Assert.False(search().IsOpened);
        Assert.False(shopField.IsFocused);
    }
}
