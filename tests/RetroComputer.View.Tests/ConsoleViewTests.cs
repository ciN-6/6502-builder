using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Instruments;
using RetroComputer.Presentation.Panels;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>The Console on screen: a fixed-width font, kept scrolled to its last line until the player scrolls up.</summary>
public sealed class ConsoleViewTests : IDisposable
{
    private readonly ConsoleViewModel _console = new(CurrentApp.Localizer);
    private readonly Window _window;
    private readonly ConsoleView _view;
    private long _count;

    public ConsoleViewTests()
    {
        _view = new ConsoleView { DataContext = _console };
        _window = new Window { Width = 600, Height = 200, Content = _view };
        _window.Show();
        Render();
    }

    public void Dispose()
    {
        _window.Close();
        _console.Dispose();
    }

    private ScrollViewer Scroller => Find<ScrollViewer>(_view, "Scroller");

    /// <summary>The sketch reads <paramref name="cycles"/> more NOP fetches, and a frame shows them.</summary>
    private void Print(int cycles)
    {
        var values = new double[ArduinoMega.Reading.Size];
        for (var n = 0; n < cycles; n++)
        {
            var slot = (int)(_count % ArduinoMega.RingLength);
            values[ArduinoMega.AddressOffset + slot] = 0xEAEA + _count;
            values[ArduinoMega.DataOffset + slot] = 0xEA;
            values[ArduinoMega.ReadWriteOffset + slot] = 1;
            _count++;
        }

        values[ArduinoMega.CountOffset] = _count;
        _console.Read(new BusMonitorReading(ArduinoMega.Reading, values));
        Render();
        Render();
    }

    private bool AtBottom => Scroller.Offset.Y >= Scroller.Extent.Height - Scroller.Viewport.Height - 2;

    [AvaloniaFact]
    public void Lines_show_in_a_fixed_width_font_and_the_last_one_stays_in_view_as_lines_arrive()
    {
        Print(40);

        var lines = _view.GetVisualDescendants().OfType<TextBlock>().Where(block => block.Classes.Contains("line")).ToList();
        Assert.NotEmpty(lines);
        Assert.Contains("Mono", lines[0].FontFamily.Name, StringComparison.Ordinal);
        Assert.True(Scroller.Extent.Height > Scroller.Viewport.Height);
        Assert.True(AtBottom);
        Assert.Contains(lines, line => line.Text == "1110101100010001   11101010   eb11  r ea" && line.IsEffectivelyVisible);

        Print(20);
        Assert.True(AtBottom);
    }

    [AvaloniaFact]
    public void Scrolled_up_by_the_player_it_stays_where_he_left_it_until_he_scrolls_back_down()
    {
        Print(40);
        Scroller.Offset = new Vector(0, 100);
        Render();
        Assert.False(_view.FollowsLastLine);

        Print(10);
        Assert.Equal(100, Scroller.Offset.Y);

        Scroller.ScrollToEnd();
        Render();
        Assert.True(_view.FollowsLastLine);
        Print(10);
        Assert.True(AtBottom);
    }

    [AvaloniaFact]
    public void The_clear_button_empties_the_lines_and_the_view_follows_the_lines_that_come_after()
    {
        Print(40);
        Assert.NotEmpty(_console.Lines);

        Click(_window, Find<Button>(_view, "ClearButton"));
        Render();

        Assert.Empty(_console.Lines);
        Assert.DoesNotContain(_view.GetVisualDescendants().OfType<TextBlock>(), block => block.Classes.Contains("line"));

        Print(40);
        Assert.True(AtBottom);
    }
}
