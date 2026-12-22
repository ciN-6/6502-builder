using Avalonia.Controls;

namespace RetroComputer.View.Screens;

public sealed partial class ShopView : UserControl, IPanelSearch
{
    public ShopView() => InitializeComponent();

    public void OpenSearch() => Search.FocusAndSelectAll();
}
