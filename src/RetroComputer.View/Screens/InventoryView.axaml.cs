using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.View.Screens;

public sealed partial class InventoryView : UserControl, IPanelSearch
{
    private InventoryViewModel? _inventory;

    public InventoryView()
    {
        InitializeComponent();
        Focusable = true;
        DataContextChanged += (_, _) =>
        {
            if (_inventory is not null)
                _inventory.PropertyChanged -= OnInventoryChanged;
            _inventory = DataContext as InventoryViewModel;
            if (_inventory is not null)
                _inventory.PropertyChanged += OnInventoryChanged;
        };
    }

    public void OpenSearch() => Search.FocusAndSelectAll();

    /// <summary>A part taken in hand takes the keyboard away from the search field: R turns the part and writes nothing.</summary>
    private void OnInventoryChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(InventoryViewModel.InHand) || _inventory?.InHand is null)
            return;
        var manager = TopLevel.GetTopLevel(this)?.FocusManager;
        if (manager?.GetFocusedElement() is Visual focused && this.IsVisualAncestorOf(focused))
            Focus();
    }
}
