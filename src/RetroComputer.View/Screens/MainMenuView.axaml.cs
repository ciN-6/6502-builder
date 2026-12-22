// PROTOTYPE, to throw away (#322): the main menu and its pages; F7 moves the careers to a page of their own.
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using RetroComputer.View.Prototype;

namespace RetroComputer.View.Screens;

public sealed partial class MainMenuView : UserControl
{
    public MainMenuView()
    {
        InitializeComponent();
        void Show()
        {
            CareersBelow.IsVisible = FolderLine.IsVisible = Look.Menu == 0;
            CareersLine.IsVisible = Look.Menu == 1;
        }
        AttachedToVisualTree += (_, _) => { Look.Changed += Show; Show(); };
        DetachedFromVisualTree += (_, _) => Look.Changed -= Show;
        AddHandler(KeyDownEvent, (_, e) => { if (e.Key == Key.Escape) Open("main"); }, RoutingStrategies.Tunnel);
    }

    public void Open(string page)
    {
        Main.IsVisible = page == "main";
        Options.IsVisible = page == "options";
        CareerList.IsVisible = page == "careers";
    }

    private void OnOptions(object? sender, RoutedEventArgs e) => Open("options");
    private void OnCareers(object? sender, RoutedEventArgs e) => Open("careers");
    private void OnBack(object? sender, RoutedEventArgs e) => Open("main");
    private void OnPalette(object? sender, RoutedEventArgs e) => Look.Set(Look.Form, Look.Palette + 1);

    // The display mode itself belongs to #314: only the text changes here.
    private void OnScreenMode(object? sender, RoutedEventArgs e) =>
        ScreenMode.Text = ScreenMode.Text == "Affichage : Plein écran" ? "Affichage : Fenêtre" : "Affichage : Plein écran";
}
