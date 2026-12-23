using Avalonia;
using Avalonia.Controls;

namespace RetroComputer.View.Look;

/// <summary>
/// A frame of 2 pixels with its title written across the top line, the same in every Palette: the frame of a Tab group,
/// and of the purchase popup. Its template is in <c>App.axaml</c>. It takes the accent when <see cref="IsAccent"/> is set,
/// as the frame of the Active panel does.
/// </summary>
public sealed class TitledFrame : ContentControl
{
    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<TitledFrame, string?>(nameof(Title));
    public static readonly StyledProperty<bool> IsAccentProperty = AvaloniaProperty.Register<TitledFrame, bool>(nameof(IsAccent));

    public static readonly StyledProperty<object?> CornerProperty = AvaloniaProperty.Register<TitledFrame, object?>(nameof(Corner));

    public static readonly StyledProperty<double> TitleSizeProperty = AvaloniaProperty.Register<TitledFrame, double>(nameof(TitleSize), 16);

    public static readonly StyledProperty<Thickness> FrameMarginProperty = AvaloniaProperty.Register<TitledFrame, Thickness>(nameof(FrameMargin), new Thickness(0, 8, 0, 0));

    static TitledFrame()
    {
        // The frame's line runs through the middle of the title, whatever its size.
        TitleSizeProperty.Changed.AddClassHandler<TitledFrame>((frame, args) =>
            frame.SetValue(FrameMarginProperty, new Thickness(0, (double)args.NewValue! / 2, 0, 0)));
        IsAccentProperty.Changed.AddClassHandler<TitledFrame>((frame, args) => frame.PseudoClasses.Set(":accent", args.NewValue is true));
    }

    /// <summary>The title, in the top line of the frame.</summary>
    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>The size of the title in the pixel font at Zoom 100%: 16, or 32 for a popup's.</summary>
    public double TitleSize
    {
        get => GetValue(TitleSizeProperty);
        set => SetValue(TitleSizeProperty, value);
    }

    /// <summary>The space above the frame's line, half the title's height; set from <see cref="TitleSize"/>.</summary>
    public Thickness FrameMargin => GetValue(FrameMarginProperty);

    /// <summary>What sits in the top line, at the right: the Console's button that clears it.</summary>
    public object? Corner
    {
        get => GetValue(CornerProperty);
        set => SetValue(CornerProperty, value);
    }

    /// <summary>Whether the frame and its title are in the accent.</summary>
    public bool IsAccent
    {
        get => GetValue(IsAccentProperty);
        set => SetValue(IsAccentProperty, value);
    }
}
