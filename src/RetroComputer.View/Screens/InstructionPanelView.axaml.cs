using Avalonia.Controls;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.View.Screens;

/// <summary>The Instruction panel. Its code-behind hands the reference under the pointer, in the explanation or a hint, to the view model.</summary>
public sealed partial class InstructionPanelView : UserControl
{
    public InstructionPanelView()
    {
        InitializeComponent();
        Explanation.ReferenceHovered += OnReferenceHovered;
        Hints.ReferenceHovered += OnReferenceHovered;
    }

    private void OnReferenceHovered(object? sender, ReferenceTarget? target) => (DataContext as InstructionPanelViewModel)?.Hover(target);
}
