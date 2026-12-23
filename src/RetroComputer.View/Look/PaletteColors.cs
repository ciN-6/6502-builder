using Avalonia.Media;

namespace RetroComputer.View.Look;

/// <summary>The colour of every role in each of the game's Palettes, by the Palette's identifier.</summary>
public static class PaletteColors
{
    private static readonly Dictionary<string, IReadOnlyDictionary<PaletteRole, Color>> Tables = new(StringComparer.Ordinal)
    {
        ["atelier"] = new Dictionary<PaletteRole, Color>
        {
            [PaletteRole.PanelBackground] = Color.Parse("#212224"),
            [PaletteRole.TabBackground] = Color.Parse("#161718"),
            [PaletteRole.InputBackground] = Color.Parse("#121314"),
            [PaletteRole.SubtleBorder] = Color.Parse("#43454A"),
            [PaletteRole.FrameStroke] = Color.Parse("#84878E"),
            [PaletteRole.Accent] = Color.Parse("#E0C060"),
            [PaletteRole.Text] = Color.Parse("#E6E4DC"),
            [PaletteRole.SecondaryText] = Color.Parse("#A8A9AC"),
            [PaletteRole.OnAccent] = Color.Parse("#161718"),
            [PaletteRole.TroubleBackground] = Color.Parse("#33191A"),
            [PaletteRole.TroubleFrame] = Color.Parse("#D9655B"),
            [PaletteRole.TroubleText] = Color.Parse("#F08070"),
            [PaletteRole.NewBackground] = Color.Parse("#18282E"),
            [PaletteRole.NewFrame] = Color.Parse("#6FB3C8"),
            [PaletteRole.Link] = Color.Parse("#7FC4DA"),
            [PaletteRole.Success] = Color.Parse("#8FD08A"),
            [PaletteRole.Highlight] = Color.Parse("#F0A040"),
            [PaletteRole.StaleBackground] = Color.Parse("#33291A"),
            [PaletteRole.Selection] = Color.Parse("#E6E4DC"),
            [PaletteRole.DisabledText] = Color.Parse("#6E7076"),
            [PaletteRole.ConsoleText] = Color.Parse("#8FD08A"),
            [PaletteRole.CodeMnemonic] = Color.Parse("#7FC4DA"),
            [PaletteRole.CodeOperand] = Color.Parse("#E6E4DC"),
            [PaletteRole.CodeLabel] = Color.Parse("#E0C060"),
            [PaletteRole.CodeDirective] = Color.Parse("#C79AC8"),
            [PaletteRole.CodeNumber] = Color.Parse("#A9CFA0"),
            [PaletteRole.CodeString] = Color.Parse("#D9A080"),
            [PaletteRole.CodeComment] = Color.Parse("#84878E"),
        },
        ["c64"] = new Dictionary<PaletteRole, Color>
        {
            [PaletteRole.PanelBackground] = Color.Parse("#1C1B3A"),
            [PaletteRole.TabBackground] = Color.Parse("#131228"),
            [PaletteRole.InputBackground] = Color.Parse("#100F22"),
            [PaletteRole.SubtleBorder] = Color.Parse("#3B3A78"),
            [PaletteRole.FrameStroke] = Color.Parse("#7C70DA"),
            [PaletteRole.Accent] = Color.Parse("#EDF171"),
            [PaletteRole.Text] = Color.Parse("#D9D6FF"),
            [PaletteRole.SecondaryText] = Color.Parse("#A29CE0"),
            [PaletteRole.OnAccent] = Color.Parse("#131228"),
            [PaletteRole.TroubleBackground] = Color.Parse("#3A1630"),
            [PaletteRole.TroubleFrame] = Color.Parse("#F07080"),
            [PaletteRole.TroubleText] = Color.Parse("#FF8A90"),
            [PaletteRole.NewBackground] = Color.Parse("#143048"),
            [PaletteRole.NewFrame] = Color.Parse("#8AE0E6"),
            [PaletteRole.Link] = Color.Parse("#8AE0E6"),
            [PaletteRole.Success] = Color.Parse("#9AE29B"),
            [PaletteRole.Highlight] = Color.Parse("#FFA860"),
            [PaletteRole.StaleBackground] = Color.Parse("#33233A"),
            [PaletteRole.Selection] = Color.Parse("#D9D6FF"),
            [PaletteRole.DisabledText] = Color.Parse("#6660A8"),
            [PaletteRole.ConsoleText] = Color.Parse("#9AE29B"),
            [PaletteRole.CodeMnemonic] = Color.Parse("#8AE0E6"),
            [PaletteRole.CodeOperand] = Color.Parse("#D9D6FF"),
            [PaletteRole.CodeLabel] = Color.Parse("#EDF171"),
            [PaletteRole.CodeDirective] = Color.Parse("#E0A0F0"),
            [PaletteRole.CodeNumber] = Color.Parse("#9AE29B"),
            [PaletteRole.CodeString] = Color.Parse("#FFB080"),
            [PaletteRole.CodeComment] = Color.Parse("#8A84C8"),
        },
        ["amber"] = new Dictionary<PaletteRole, Color>
        {
            [PaletteRole.PanelBackground] = Color.Parse("#19140C"),
            [PaletteRole.TabBackground] = Color.Parse("#0F0C07"),
            [PaletteRole.InputBackground] = Color.Parse("#0B0905"),
            [PaletteRole.SubtleBorder] = Color.Parse("#4A3512"),
            [PaletteRole.FrameStroke] = Color.Parse("#A8741A"),
            [PaletteRole.Accent] = Color.Parse("#FFB000"),
            [PaletteRole.Text] = Color.Parse("#F5DDB0"),
            [PaletteRole.SecondaryText] = Color.Parse("#BE9650"),
            [PaletteRole.OnAccent] = Color.Parse("#140F06"),
            [PaletteRole.TroubleBackground] = Color.Parse("#3A120A"),
            [PaletteRole.TroubleFrame] = Color.Parse("#FF6A4A"),
            [PaletteRole.TroubleText] = Color.Parse("#FF7A5C"),
            [PaletteRole.NewBackground] = Color.Parse("#16281C"),
            [PaletteRole.NewFrame] = Color.Parse("#8FC8B8"),
            [PaletteRole.Link] = Color.Parse("#8FC8B8"),
            [PaletteRole.Success] = Color.Parse("#B8D060"),
            [PaletteRole.Highlight] = Color.Parse("#FFFF70"),
            [PaletteRole.StaleBackground] = Color.Parse("#33270F"),
            [PaletteRole.Selection] = Color.Parse("#F5DDB0"),
            [PaletteRole.DisabledText] = Color.Parse("#80632F"),
            [PaletteRole.ConsoleText] = Color.Parse("#FFB000"),
            [PaletteRole.CodeMnemonic] = Color.Parse("#FFB000"),
            [PaletteRole.CodeOperand] = Color.Parse("#F5DDB0"),
            [PaletteRole.CodeLabel] = Color.Parse("#FFE9A0"),
            [PaletteRole.CodeDirective] = Color.Parse("#E89070"),
            [PaletteRole.CodeNumber] = Color.Parse("#B8D060"),
            [PaletteRole.CodeString] = Color.Parse("#8FC8B8"),
            [PaletteRole.CodeComment] = Color.Parse("#9A7A40"),
        },
    };

    /// <summary>The colour of every role in the Palette <paramref name="id"/>; Atelier's when the identifier is unknown.</summary>
    public static IReadOnlyDictionary<PaletteRole, Color> Of(string? id) =>
        id is not null && Tables.TryGetValue(id, out var table) ? table : Tables["atelier"];
}
