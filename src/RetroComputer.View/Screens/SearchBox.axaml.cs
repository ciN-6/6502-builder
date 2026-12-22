using Avalonia.Controls;
using Avalonia.Interactivity;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.View.Screens;

/// <summary>The search field above a panel's list: placeholder text, and a × that clears it. Shared by the Shop and the Inventory.</summary>
public sealed partial class SearchBox : UserControl
{
    public SearchBox() => InitializeComponent();

    private void OnClear(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ISearchField search)
            search.Text = "";
    }
}
