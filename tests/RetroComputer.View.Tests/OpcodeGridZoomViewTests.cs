using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The grid of the Opcode sheet in its drawer: its 16 columns stay in sight whatever the panel's Zoom and width.</summary>
public sealed class OpcodeGridZoomViewTests : IDisposable
{
    private readonly Game.Logic.LogicThread _logic = CurrentApp.StartLogicThread();
    private readonly MainWindow _window;

    public OpcodeGridZoomViewTests()
    {
        _window = CurrentApp.CreateMainWindow(_logic);
        _window.Width = 1600;
        _window.Height = 900;
        _window.Show();
        Click(_window, Find<Button>(_window, "NewCareerButton"));
        Until(() => Career.Announcement.IsShown);
        Buy(Career, "core.w65c02s");
        Career.Drawers.OpenPanel(CorePanels.OpcodeSheet);
        Career.OpcodeSheet.Mode = Game.OpcodeSheetMode.Grid;
        Settle();
    }

    public void Dispose()
    {
        _window.Close();
        _logic.Dispose();
    }

    private CareerViewModel Career => Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);

    private OpcodeSheetView Sheet => _window.GetVisualDescendants().OfType<OpcodeSheetView>().Single();

    private List<Button> Cells =>
        [.. Find<ItemsControl>(Sheet, "GridRows").GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("cell"))];

    /// <summary>What the player sees of the panel, in the window.</summary>
    private Rect Visible
    {
        get
        {
            var viewport = Sheet.GetVisualAncestors().OfType<ScrollViewer>().First();
            return new Rect(viewport.TranslatePoint(default, _window)!.Value, viewport.Viewport);
        }
    }

    private Rect InWindow(Visual control) =>
        new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(_window)!.Value);

    private void Set(int zoom, double width)
    {
        var drawer = Career.Drawers.Right;
        drawer.Resize(width);
        var panel = drawer.ActiveTab!;
        panel.ResetZoom();
        while (panel.Zoom < zoom)
            panel.ZoomIn();
        while (panel.Zoom > zoom)
            panel.ZoomOut();
        Settle();
        Assert.Equal(zoom, panel.Zoom);
    }

    [AvaloniaTheory]
    [InlineData(100, 700)]
    [InlineData(200, 700)]
    [InlineData(100, 300)]
    [InlineData(200, 300)]
    [InlineData(50, 300)]
    public void All_sixteen_columns_lie_inside_the_visible_panel(int zoom, double width)
    {
        Set(zoom, width);

        var visible = Visible;
        foreach (var cell in Cells.Take(16))
        {
            Assert.InRange(InWindow(cell).Left, visible.Left - 0.5, visible.Right);
            Assert.InRange(InWindow(cell).Right, visible.Left, visible.Right + 0.5);
        }

        var labels = Sheet.GetVisualDescendants().OfType<TextBlock>().Where(text => text.Text == "_F" || text.Text == "F").ToList();
        Assert.All(labels.Where(text => text.IsEffectivelyVisible), label => Assert.True(InWindow(label).Right <= visible.Right + 0.5));
        Assert.Equal(zoom, Career.Drawers.Right.ActiveTab!.Zoom);
    }

    /// <summary>How high a mnemonic of the grid is seen: the size the grid is drawn at.</summary>
    private double MnemonicHeight => InWindow(Cells[0].GetVisualDescendants().OfType<TextBlock>().First()).Height;

    [AvaloniaFact]
    public void The_grid_grows_with_the_Zoom_until_it_fills_the_panel_and_further_only_when_the_panel_widens()
    {
        Set(50, 700);
        var small = MnemonicHeight;
        var under = InWindow(Find<TextBlock>(Sheet, "ChooseCell")).Height;
        Set(100, 700);
        var normal = MnemonicHeight;
        Set(150, 700);
        var filled = MnemonicHeight;
        Set(200, 700);
        var stopped = MnemonicHeight;

        Assert.True(small < normal && normal < filled, $"{small}, {normal}, {filled}");
        Assert.Equal(filled, stopped, filled * 0.03);
        // The rest of the panel still zooms: the line under the grid is at least four times as high at 200 % as at 50 %.
        Assert.True(InWindow(Find<TextBlock>(Sheet, "ChooseCell")).Height >= under * 4 - 0.5);

        Set(200, 900);
        Assert.True(MnemonicHeight > stopped * 1.2, $"{stopped} then {MnemonicHeight}");
    }

    [AvaloniaFact]
    public void A_shrunk_grid_still_answers_the_pointer_and_shows_the_opcode_in_a_tooltip()
    {
        Set(200, 300);
        var cell = Cells[0xA9];
        var at = InWindow(cell).Center;

        _window.MouseMove(at, RawInputModifiers.None);
        Render();
        Assert.True(cell.IsPointerOver);
        ToolTip.SetIsOpen(cell, true);
        Render();
        Assert.Equal(((OpcodeCell)cell.DataContext!).OpcodeText, ToolTip.GetTip(cell));

        Click(_window, at);
        Render();
        Assert.Equal(0xA9, Career.OpcodeSheet.SelectedOpcode);
        ToolTip.SetIsOpen(cell, false);
    }
}
