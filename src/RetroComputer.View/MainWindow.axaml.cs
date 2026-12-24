using Avalonia.Controls;

namespace RetroComputer.View;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var time = (Avalonia.Application.Current as App)?.Time ?? TimeProvider.System;
        Screen.PageTransition = new ScreenFade(TimeSpan.FromSeconds(0.25), time);
        FrameLoop = new FrameLoop(this, time);
        Opened += (_, _) => FrameLoop.Start();
        Closed += (_, _) => FrameLoop.Stop();
    }

    /// <summary>The frame loop, which runs while the window is open.</summary>
    public FrameLoop FrameLoop { get; }
}
