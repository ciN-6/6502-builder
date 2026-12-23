using Avalonia.Controls;
using Avalonia.Input;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.View.Screens;

/// <summary>The section of one placed part in the Control panel: pointing at it highlights its part on the workbench.</summary>
public sealed partial class ControlSectionView : UserControl
{
    public ControlSectionView() => InitializeComponent();

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        (DataContext as ControlSectionViewModel)?.Point(true);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        (DataContext as ControlSectionViewModel)?.Point(false);
    }
}
