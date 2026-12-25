using RetroComputer.Game.Drawers;

namespace RetroComputer.Presentation.Drawers;

/// <summary>The panels of the core mod, in their default order within each drawer.</summary>
public static class CorePanels
{
    public const string Inventory = "core.inventory";
    public const string Shop = "core.shop";
    public const string Instruction = "core.instruction";
    public const string TechTree = "core.tech-tree";
    public const string Editor = "core.editor";
    public const string Calculator = "core.calculator";

    /// <summary>
    /// What every Datasheet panel's id starts with: one panel for each part, <c>core.datasheet:core.w65c02s</c>. Made when the
    /// player opens one, not listed among <see cref="All"/>.
    /// </summary>
    public const string DatasheetPrefix = "core.datasheet:";

    /// <summary>The id the Zoom of every Datasheet is kept under: one level for all of them.</summary>
    public const string DatasheetZoom = "core.datasheet";

    /// <summary>The id of the Datasheet panel of a part.</summary>
    public static string DatasheetOf(string partId) => DatasheetPrefix + partId;

    /// <summary>The part whose Datasheet a panel id names, or <see langword="null"/> when it names none.</summary>
    public static string? PartOfDatasheet(string panelId) =>
        panelId.StartsWith(DatasheetPrefix, StringComparison.Ordinal) ? panelId[DatasheetPrefix.Length..] : null;

    public const string OpcodeSheet = "core.opcode-sheet";

    /// <summary>The Editor's Assembly tab: not a panel of its own, but a tech opens it as one, by this id.</summary>
    public const string EditorAssembly = "core.editor.assembly";
    public const string Console = "core.console";

    /// <summary>The Control panel: what the player operates by hand on the workbench, there from the start of a career.</summary>
    public const string ControlPanel = "core.control-panel";
    public const string ArduinoMegaFace = "core.face.arduino-mega";
    public const string OscilloscopeFace = "core.face.oscilloscope";

    /// <summary>The face a placed part makes useful, by part id: the instruments'.</summary>
    public static IReadOnlyDictionary<string, string> Faces { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["core.arduino-mega"] = ArduinoMegaFace,
        ["core.oscilloscope"] = OscilloscopeFace,
    };

    public static IReadOnlyList<PanelDefinition> All { get; } =
    [
        new(Inventory, "core.ui.panel.inventory", DrawerSide.Left),
        new(Shop, "core.ui.panel.shop", DrawerSide.Left),
        new(Instruction, "core.ui.panel.instruction", DrawerSide.Right),
        new(TechTree, "core.ui.panel.tech-tree", DrawerSide.Right),
        new(Editor, "core.ui.panel.editor", DrawerSide.Right),
        new(Calculator, "core.ui.panel.calculator", DrawerSide.Right),
        new(OpcodeSheet, "core.ui.panel.opcode-sheet", DrawerSide.Right),
        new(Console, "core.ui.panel.console", DrawerSide.Bottom),
        new(ControlPanel, "core.ui.panel.control-panel", DrawerSide.Top),
        new(ArduinoMegaFace, "core.ui.panel.arduino-mega", DrawerSide.Top),
        new(OscilloscopeFace, "core.ui.panel.oscilloscope", DrawerSide.Bottom),
    ];
}
