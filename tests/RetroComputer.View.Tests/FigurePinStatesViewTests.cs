using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Mods.Core.Cpu;
using RetroComputer.Presentation.Explanations;
using RetroComputer.View.Explanations;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The figures of an explanation drawn with the state of their pins: the colour of a highlighted pin follows the states the
/// view is given, headless, and the Datasheet's figures, given none, keep their colours.
/// </summary>
public sealed class FigurePinStatesViewTests
{
    private const int Pin = 1;

    private static IFigure Pinout() =>
        Assert.Single(new CoreMod().FigureKinds).Read($"core.w65c02s highlight={Pin}", id => id == W65C02S.Data.Id ? W65C02S.Data : null);

    private static IReadOnlyDictionary<IFigure, IReadOnlyDictionary<int, PinState>> Of(IFigure figure, PinState state) =>
        new Dictionary<IFigure, IReadOnlyDictionary<int, PinState>> { [figure] = new Dictionary<int, PinState> { [Pin] = state } };

    private static (Window Window, ExplanationView View, FigureControl Control) Show(IFigure figure)
    {
        var view = new ExplanationView { Document = new ExplanationDocument([new Figure("pinout", "core.w65c02s", figure)]) };
        var window = new Window { Content = view, Width = 400, Height = 600 };
        window.Show();
        Render();
        return (window, view, view.GetVisualDescendants().OfType<FigureControl>().Single());
    }

    /// <summary>The colour of the lead of the highlighted pin: pin 1, the first on the left, a hundred thousandths of an inch down.</summary>
    private static (byte R, byte G, byte B) LeadColour(Window window, FigureControl control)
    {
        var at = control.TranslatePoint(new Point(420 * control.Scale, 100 * control.Scale), window)!.Value;
        using var frame = window.CaptureRenderedFrame()!;
        var pixel = new byte[4];
        var pinned = GCHandle.Alloc(pixel, GCHandleType.Pinned);
        try
        {
            frame.CopyPixels(new PixelRect((int)at.X, (int)at.Y, 1, 1), pinned.AddrOfPinnedObject(), 4, 4);
        }
        finally
        {
            pinned.Free();
        }
        return frame.Format == Avalonia.Platform.PixelFormat.Bgra8888 ? (pixel[2], pixel[1], pixel[0]) : (pixel[0], pixel[1], pixel[2]);
    }

    private static bool IsNear((byte R, byte G, byte B) pixel, PaintColor colour) =>
        Math.Abs(pixel.R - colour.R) < 0x20 && Math.Abs(pixel.G - colour.G) < 0x20 && Math.Abs(pixel.B - colour.B) < 0x20;

    [AvaloniaFact]
    public void A_highlighted_pin_is_drawn_yellow_green_red_and_yellow_again_as_the_states_change()
    {
        var figure = Pinout();
        var (window, view, control) = Show(figure);
        Assert.True(IsNear(LeadColour(window, control), PinoutFigure.Highlight), "Without states the pin is yellow.");

        view.PinStates = Of(figure, PinState.Right);
        Render();
        Assert.True(IsNear(LeadColour(window, control), PinoutFigure.RightColour), "A right pin is green.");

        view.PinStates = Of(figure, PinState.Wrong);
        Render();
        Assert.True(IsNear(LeadColour(window, control), PinoutFigure.WrongColour), "A wrong pin is red.");

        view.PinStates = Of(figure, PinState.Pending);
        Render();
        Assert.True(IsNear(LeadColour(window, control), PinoutFigure.Highlight), "A pending pin is yellow again.");
    }

    [AvaloniaFact]
    public void A_figure_with_states_for_another_figure_only_stays_yellow()
    {
        var (window, view, control) = Show(Pinout());

        view.PinStates = Of(Pinout(), PinState.Wrong);
        Render();

        Assert.True(IsNear(LeadColour(window, control), PinoutFigure.Highlight));
    }
}
