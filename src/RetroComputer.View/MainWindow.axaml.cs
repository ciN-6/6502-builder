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
            SceneButton.Content = "Scène " + Look.Scenes[Look.Scene];
            PaletteButton.Content = "Palette " + Look.Palettes[Look.Palette];
            MessagesButton.Content = Look.Messages ? "Messages : oui" : "Messages : non";
        }
        SceneButton.Click += (_, _) => Look.Show(Look.Scene + 1);
        PaletteButton.Click += (_, _) => Look.Set(Look.Palette + 1);
        MessagesButton.Click += (_, _) => Look.Toggle(!Look.Messages);
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.F6) Look.Show(Look.Scene + 1);
            else if (e.Key == Key.F10) Look.Toggle(!Look.Messages);
            else if (e.Key == Key.F8) Look.Set(Look.Palette + (e.KeyModifiers == KeyModifiers.Shift ? -1 : 1));
            else if (e.Key == Key.Enter && Look.Popup?.BuyCommand.CanExecute(null) == true) { Look.Popup.BuyCommand.Execute(null); e.Handled = true; }
            else if (e.Key == Key.Escape && Look.Popup is { } popup) { popup.RefuseCommand.Execute(null); e.Handled = true; }
        }, RoutingStrategies.Tunnel);
        Look.Changed += Label;
        Label();
    }

    /// <summary>The frame loop, which runs while the window is open.</summary>
    public FrameLoop FrameLoop { get; }

    public void ShowBar(bool shown) => Bar.IsVisible = shown;
}
