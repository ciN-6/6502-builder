// PROTOTYPE, to throw away (#322): three main menus on the same screen, F7 switches.
using Avalonia.Controls;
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
            Control[] menus = [Boot, Frames, ChipMenu];
            for (var i = 0; i < menus.Length; i++) menus[i].IsVisible = i == Look.Menu;
            Button[] picks = [PickC64, PickAmbre, PickAtelier];
            for (var i = 0; i < picks.Length; i++) picks[i].Classes.Set("on", i == Look.Palette);
        }
        AttachedToVisualTree += (_, _) => { Look.Changed += Show; Show(); };
        DetachedFromVisualTree += (_, _) => Look.Changed -= Show;
        PickC64.Click += (_, _) => Look.Set(Look.Form, 0);
        PickAmbre.Click += (_, _) => Look.Set(Look.Form, 1);
        PickAtelier.Click += (_, _) => Look.Set(Look.Form, 2);
    }

    private void OnPalette(object? sender, RoutedEventArgs e) => Look.Set(Look.Form, Look.Palette + 1);

    // The display mode belongs to #314: the button only shows its place.
    private void OnScreenMode(object? sender, RoutedEventArgs e) { }

    private void OnCareers(object? sender, RoutedEventArgs e) => ChipCareers.IsVisible = !ChipCareers.IsVisible;
}
