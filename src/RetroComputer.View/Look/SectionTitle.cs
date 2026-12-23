using Avalonia;
using Avalonia.Controls.Primitives;

namespace RetroComputer.View.Look;

/// <summary>
/// A title followed by a line of 2 pixels to the right edge: the head of a sub-part of a panel, and of a Section. Inside a
/// panel nothing is framed; this is what sets one part off from the next. Its template is in <c>App.axaml</c>.
/// </summary>
public sealed class SectionTitle : TemplatedControl
{
    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<SectionTitle, string?>(nameof(Title));

    /// <summary>The title, before the line.</summary>
    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }
}
