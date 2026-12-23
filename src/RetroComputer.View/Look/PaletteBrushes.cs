using Avalonia.Controls;
using Avalonia.Media;
using RetroComputer.Presentation.Look;

namespace RetroComputer.View.Look;

/// <summary>
/// One brush per <see cref="PaletteRole"/>, shared by every view and changed in place when the player's Palette changes:
/// whatever holds one of these brushes, on screen or not, takes the new colour at once. The brushes sit in the
/// application's resources under <c>&lt;Role&gt;Brush</c> (<c>AccentBrush</c>); the Fluent theme's own resources for
/// fields, lists and scroll bars point at the same brushes.
/// </summary>
public sealed class PaletteBrushes
{
    private readonly Dictionary<PaletteRole, SolidColorBrush> _brushes = [];

    /// <summary>
    /// Takes the brush of every role from <paramref name="resources"/>, where the application's XAML declares them,
    /// points the theme's resources at them and colours them with <paramref name="palette"/>.
    /// </summary>
    public PaletteBrushes(IResourceDictionary resources, PaletteChoice palette)
    {
        foreach (var role in Enum.GetValues<PaletteRole>())
        {
            var key = KeyOf(role);
            if (!resources.TryGetResource(key, null, out var found) || found is not SolidColorBrush brush)
                throw new InvalidOperationException($"The application's resources declare no brush {key}.");
            _brushes[role] = brush;
        }

        PointTheme(resources);
        Apply(palette);
    }

    /// <summary>The Palette whose colours the brushes hold.</summary>
    public PaletteChoice Current { get; private set; } = Palettes.Default;

    /// <summary>The Palette changed and every brush holds its colours.</summary>
    public event EventHandler? Changed;

    /// <summary>The resource key of a role's brush.</summary>
    public static string KeyOf(PaletteRole role) => role + "Brush";

    /// <summary>The brush of a role.</summary>
    public SolidColorBrush this[PaletteRole role] => _brushes[role];

    /// <summary>Gives every brush the colour its role has in <paramref name="palette"/>, in place.</summary>
    public void Apply(PaletteChoice palette)
    {
        var colors = PaletteColors.Of(palette.Id);
        foreach (var (role, brush) in _brushes)
            brush.Color = colors[role];
        Current = palette;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// The Fluent theme's colours changed live reach neither the fields nor the scroll bars, so their resources are
    /// the Palette's brushes themselves.
    /// </summary>
    private void PointTheme(IResourceDictionary resources)
    {
        void Point(PaletteRole role, params string[] keys)
        {
            foreach (var key in keys)
                resources[key] = _brushes[role];
        }

        Point(PaletteRole.InputBackground,
            "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused", "TextControlBackgroundDisabled",
            "ComboBoxBackground", "ComboBoxBackgroundPointerOver", "ComboBoxBackgroundPressed", "ComboBoxBackgroundUnfocused",
            "ComboBoxBackgroundDisabled");
        Point(PaletteRole.SubtleBorder,
            "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "TextControlBorderBrushDisabled",
            "ComboBoxBorderBrush", "ComboBoxBorderBrushPointerOver", "ComboBoxBorderBrushPressed", "ComboBoxBorderBrushDisabled",
            "ComboBoxDropDownBorderBrush");
        Point(PaletteRole.Accent, "TextControlBorderBrushFocused", "ComboBoxBackgroundBorderBrushFocused");
        Point(PaletteRole.Text,
            "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused",
            "ComboBoxForeground", "ComboBoxForegroundFocused", "ComboBoxForegroundFocusedPressed", "ComboBoxItemForeground",
            "ComboBoxItemForegroundPointerOver", "ComboBoxItemForegroundPressed", "ComboBoxItemForegroundSelected",
            "ComboBoxItemForegroundSelectedPointerOver", "ComboBoxItemForegroundSelectedPressed",
            "ComboBoxDropDownGlyphForeground", "ComboBoxDropDownGlyphForegroundFocused", "ComboBoxDropDownGlyphForegroundFocusedPressed");
        Point(PaletteRole.DisabledText,
            "TextControlForegroundDisabled", "TextControlPlaceholderForegroundDisabled", "ComboBoxForegroundDisabled",
            "ComboBoxItemForegroundDisabled", "ComboBoxItemForegroundSelectedDisabled", "ComboBoxDropDownGlyphForegroundDisabled");
        Point(PaletteRole.SecondaryText,
            "TextControlPlaceholderForeground", "TextControlPlaceholderForegroundPointerOver",
            "TextControlPlaceholderForegroundFocused", "ComboBoxPlaceHolderForeground", "ComboBoxPlaceHolderForegroundFocusedPressed");
        Point(PaletteRole.PanelBackground, "ComboBoxDropDownBackground", "ComboBoxItemBackground", "ComboBoxItemBackgroundDisabled");
        Point(PaletteRole.SubtleBorder,
            "ComboBoxItemBackgroundPointerOver", "ComboBoxItemBackgroundPressed", "ComboBoxItemBackgroundSelected",
            "ComboBoxItemBackgroundSelectedPointerOver", "ComboBoxItemBackgroundSelectedPressed", "ComboBoxItemBackgroundSelectedDisabled");
        // A scroll bar is its thumb alone: a solid block in the colour of the frames, on no track.
        Point(PaletteRole.FrameStroke,
            "ScrollBarThumbFill", "ScrollBarThumbFillPointerOver", "ScrollBarThumbFillPressed", "ScrollBarThumbFillDisabled",
            "ScrollBarPanningThumbBackground", "ScrollBarButtonArrowForeground", "ScrollBarButtonArrowForegroundPointerOver",
            "ScrollBarButtonArrowForegroundPressed", "ScrollBarButtonArrowForegroundDisabled");
        foreach (var key in new[]
        {
            "ScrollBarBackground", "ScrollBarBackgroundPointerOver", "ScrollBarBorderBrush", "ScrollBarTrackFill", "ScrollBarTrackFillPointerOver",
            "ScrollBarTrackStroke", "ScrollBarTrackStrokePointerOver", "ScrollBarButtonBackground", "ScrollBarButtonBackgroundPointerOver",
            "ScrollBarButtonBackgroundPressed", "ScrollBarButtonBackgroundDisabled", "ScrollBarButtonBorderBrush",
            "ScrollBarButtonBorderBrushPointerOver", "ScrollBarButtonBorderBrushPressed", "ScrollBarButtonBorderBrushDisabled",
            "ScrollViewerScrollBarsSeparatorBackground",
        })
            resources[key] = Brushes.Transparent;
    }
}
