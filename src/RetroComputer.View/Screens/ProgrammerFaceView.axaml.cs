using Avalonia.Controls;

namespace RetroComputer.View.Screens;

/// <summary>The programmer's face, in a drawer.</summary>
public sealed partial class ProgrammerFaceView : UserControl
{
    /// <summary>One row of the ZIF socket's contacts: 14, as many as a 28-pin chip has on each side.</summary>
    public static IReadOnlyList<int> ContactRow { get; } = [.. Enumerable.Range(1, 14)];

    public ProgrammerFaceView() => InitializeComponent();
}
