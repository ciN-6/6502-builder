using Avalonia.Controls;

namespace RetroComputer.View.Screens;

/// <summary>The oscilloscope's face. Its code-behind gives the screen the height the settings under it leave.</summary>
public sealed partial class OscilloscopeView : UserControl
{
    /// <summary>The lowest the screen gets: low enough that the first row of settings stays in a drawer at its usual height.</summary>
    private const double LowestScreen = 110;

    public OscilloscopeView()
    {
        InitializeComponent();
        Scroller.SizeChanged += (_, _) => FitScreen();
        Under.SizeChanged += (_, _) => FitScreen();
    }

    private void FitScreen() =>
        ScopeScreen.Height = Math.Max(LowestScreen, Scroller.Bounds.Height - Under.Bounds.Height - Under.Margin.Top);
}
