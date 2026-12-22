using Avalonia.Controls;
using Avalonia.Interactivity;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.View.Screens;

public sealed partial class OpcodeSheetView : UserControl
{
    public OpcodeSheetView() => InitializeComponent();

    /// <summary>A cell of the grid was clicked: the sheet shows its opcode.</summary>
    private void OnCellClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: OpcodeCell cell } && DataContext is OpcodeSheetViewModel sheet)
            sheet.SelectCell(cell.Opcode);
    }
}
