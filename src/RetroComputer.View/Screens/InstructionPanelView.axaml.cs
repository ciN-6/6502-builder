using Avalonia.Controls;
using RetroComputer.Presentation.Explanations;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.View.Screens;

/// <summary>
/// The Instruction panel. Its code-behind bounds the progress's height and hands
/// the reference under the pointer, in the explanation or a hint, to the view model.
/// </summary>
public sealed partial class InstructionPanelView : UserControl
{
    public InstructionPanelView()
    {
        InitializeComponent();
        Explanation.ReferenceHovered += OnReferenceHovered;
        Hints.ReferenceHovered += OnReferenceHovered;
        // In a short drawer the progress takes at most as much height as it leaves the explanation.
        UnderChoice.SizeChanged += (_, e) => Progress.MaxHeight = Math.Max(0, (e.NewSize.Height - Progress.Margin.Bottom) / 2);
    }

    private void OnReferenceHovered(object? sender, ReferenceTarget? target) => (DataContext as InstructionPanelViewModel)?.Hover(target);
}
