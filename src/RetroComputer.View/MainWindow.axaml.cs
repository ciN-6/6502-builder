using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using RetroComputer.View.Prototype;

namespace RetroComputer.View;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        FrameLoop = new FrameLoop(this);
        Opened += (_, _) => FrameLoop.Start();
        Closed += (_, _) => FrameLoop.Stop();
        void Label()
        {
            FormButton.Content = "Menu " + Look.Menus[Look.Menu];
            PaletteButton.Content = "Palette " + Look.Palettes[Look.Palette];
        }
        FormButton.Click += (_, _) => Look.SetMenu(Look.Menu + 1);
        PaletteButton.Click += (_, _) => Look.Set(Look.Form, Look.Palette + 1);
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.F7) Look.SetMenu(Look.Menu + (e.KeyModifiers == KeyModifiers.Shift ? -1 : 1));
            else if (e.Key == Key.F9) Look.SetScan(!Look.Scan);
            else if (e.Key == Key.F10) Look.Toggle(Look.Symbols, !Look.Messages);
            else if (e.Key == Key.F8) Look.Set(Look.Form, Look.Palette + (e.KeyModifiers == KeyModifiers.Shift ? -1 : 1));
        }, RoutingStrategies.Tunnel);
        Look.Changed += Label;
        Label();
    }

    /// <summary>The frame loop, which runs while the window is open.</summary>
    public FrameLoop FrameLoop { get; }

    public void ShowBar(bool shown) => Bar.IsVisible = shown;
}
