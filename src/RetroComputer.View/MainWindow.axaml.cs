using Avalonia.Controls;

namespace RetroComputer.View;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        FrameLoop = new FrameLoop(this);
        Opened += (_, _) => FrameLoop.Start();
        Closed += (_, _) => FrameLoop.Stop();
    }

    /// <summary>The frame loop, which runs while the window is open.</summary>
    public FrameLoop FrameLoop { get; }
}
