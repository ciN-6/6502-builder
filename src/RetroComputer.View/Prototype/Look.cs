// PROTOTYPE, to throw away (#324): the faces, the notices and the buy popup in the 8-bit look, on the real career screen,
// switched live: F6 scene, F8 palette, F10 notices.
using System.Reflection;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Game.Drawers;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;

namespace RetroComputer.View.Prototype;

public static class Look
{
    public static readonly string[] Palettes = ["1  C64", "2  Ambre", "3  Atelier"];
    public static readonly string[] Scenes = ["A", "B", "C"];

    private static readonly string[] MeaningKeys =
        ["RefusalBrush", "RefusalEdgeBrush", "DebtBrush", "ErrorBrush", "AnnouncementBrush", "NewsEdgeBrush", "NewBrush", "SelectionBrush", "HighlightBrush",
         "LinkBrush", "ConsoleBrush", "SuccessBrush", "WarningBrush", "WarningBackBrush", "DisabledBrush",
         "MnemonicBrush", "OperandBrush", "LabelBrush", "DirectiveBrush", "NumberBrush", "StringBrush", "CommentBrush", "AddressBrush", "CpuAddressBrush"];

    // refusal back, refusal edge, debt, error, news back, news edge, new, selection, highlight, link, console, success, warning, warning back, disabled,
    // mnemonic, operand, label, directive, number, string, comment, address, cpu address. By palette (C64, Ambre, Atelier).
    private static readonly string[][] Meanings =
    [
            ["#3A1630", "#F07080", "#FF8A90", "#FF8A90", "#143048", "#8AE0E6", "#8AE0E6", "#D9D6FF", "#FFA860", "#8AE0E6", "#9AE29B", "#9AE29B", "#FFA860", "#33233A", "#6660A8",
             "#8AE0E6", "#D9D6FF", "#EDF171", "#E0A0F0", "#9AE29B", "#FFB080", "#8A84C8", "#8A84C8", "#A29CE0"],
            ["#3A120A", "#FF6A4A", "#FF7A5C", "#FF7A5C", "#16281C", "#8FC8B8", "#8FC8B8", "#F5DDB0", "#FFFF70", "#8FC8B8", "#FFB000", "#B8D060", "#FFFF70", "#33270F", "#80632F",
             "#FFB000", "#F5DDB0", "#FFE9A0", "#E89070", "#B8D060", "#8FC8B8", "#9A7A40", "#9A7A40", "#BE9650"],
            ["#33191A", "#D9655B", "#F08070", "#F08070", "#18282E", "#6FB3C8", "#6FB3C8", "#E6E4DC", "#F0A040", "#7FC4DA", "#8FD08A", "#8FD08A", "#F0A040", "#33291A", "#6E7076",
             "#7FC4DA", "#E6E4DC", "#E0C060", "#C79AC8", "#A9CFA0", "#D9A080", "#84878E", "#84878E", "#A8A9AC"],
    ];

    // panel, strip, edge, line, accent, text, muted, tab hover, well, backdrop, light bevel, dark bevel, ink (text on accent or line)
    private static readonly string[][] Colours =
    [
        ["#1C1B3A", "#131228", "#3B3A78", "#7C70DA", "#EDF171", "#D9D6FF", "#A29CE0", "#2A2956", "#100F22", "#131228", "#5B57B0", "#0A0916", "#131228"],
        ["#19140C", "#0F0C07", "#4A3512", "#A8741A", "#FFB000", "#F5DDB0", "#BE9650", "#2C2212", "#0B0905", "#0F0C07", "#6E5020", "#060402", "#140F06"],
        ["#212224", "#161718", "#43454A", "#84878E", "#E0C060", "#E6E4DC", "#A8A9AC", "#303236", "#121314", "#161718", "#5C5F66", "#0B0C0D", "#161718"],
    ];

    private static readonly string[] Keys =
        ["PanelBrush", "StripBrush", "EdgeBrush", "LineBrush", "AccentBrush", "TextBrush", "MutedBrush", "TabHoverBrush", "WellBrush", "BackdropBrush", "LightBrush", "DarkBrush", "InkBrush"];

    /// <summary>The detail of the panels, frozen to variant 1, "Traits" (#323).</summary>
    public static int Form => 0;
    public static int Palette { get; private set; }
    public static int Scene { get; private set; }
    public static bool Messages { get; private set; }
    /// <summary>The popup of the scene shown, built by hand; the career's own is left alone.</summary>
    public static CopyNeededViewModel? Popup { get; private set; }
    private static CareerView? _view;
    private static CareerViewModel? _career;

    public static event Action? Changed;

    public static void Toggle(bool messages) { Messages = messages; Changed?.Invoke(); }

    public static void Set(int palette)
    {
        Palette = (palette + Palettes.Length) % Palettes.Length;
        Apply();
        // Text already laid out keeps the colour it was drawn with: ask for it again.
        foreach (var visual in _view?.GetVisualDescendants().ToList() ?? [])
        {
            if (visual is AvaloniaEdit.Rendering.TextView code) code.Redraw();
            visual.InvalidateVisual();
        }
        if (_view is not null) Mark(_view);
        Changed?.Invoke();
    }

    /// <summary>Marks a view with the detail of the panels.</summary>
    public static void Mark(Control view)
    {
        view.Classes.Set("detail-1", true);
        if (view is CareerView career) _view = career;
    }

    /// <summary>Marks the group of the active panel, and the one that shows the Console.</summary>
    public static void MarkActive(CareerView view)
    {
        if (view.DataContext is not CareerViewModel career) return;
        var active = career.Drawers.ActivePanel;
        foreach (var box in view.GetVisualDescendants().OfType<DockPanel>().Where(panel => panel.Classes.Contains("group-box")).ToList())
        {
            if (box.DataContext is not TabGroupViewModel group) continue;
            box.Classes.Set("active-panel", active is not null && group.ActiveTab == active);
            var console = group.ActiveTab?.Content as ConsoleViewModel;
            box.Classes.Set("has-action", console is not null);
            foreach (var button in box.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("frame-action")))
                button.Command = console?.ClearCommand;
        }
    }

    public static void Apply()
    {
        var app = Application.Current!;
        var colours = Colours[Palette].Select(Color.Parse).ToArray();
        for (var i = 0; i < Keys.Length; i++) ((SolidColorBrush)app.Resources[Keys[i]]!).Color = colours[i];
        ((SolidColorBrush)app.Resources["TabActiveBrush"]!).Color = colours[7];
        for (var i = 0; i < MeaningKeys.Length; i++) ((SolidColorBrush)app.Resources[MeaningKeys[i]]!).Color = Color.Parse(Meanings[Palette][i]);
        var theme = app.Styles.OfType<FluentTheme>().First();
        Color Fade(byte a) => new(a, colours[5].R, colours[5].G, colours[5].B);
        var fluent = theme.Palettes[ThemeVariant.Dark];
        fluent.Accent = colours[3];
        fluent.RegionColor = colours[0];
        fluent.AltHigh = colours[8];
        fluent.AltMediumHigh = colours[8];
        fluent.AltMedium = colours[8];
        fluent.AltMediumLow = colours[8];
        fluent.AltLow = colours[8];
        fluent.BaseHigh = colours[5];
        fluent.BaseMediumHigh = colours[5];
        fluent.BaseMedium = colours[6];
        fluent.BaseMediumLow = colours[3];
        fluent.BaseLow = Fade(0x33);
        fluent.ChromeMedium = colours[1];
        fluent.ChromeMediumLow = colours[0];
        fluent.ChromeLow = colours[1];
        fluent.ChromeHigh = colours[3];
        fluent.ChromeAltLow = colours[5];
        fluent.ChromeGray = colours[6];
        fluent.ChromeDisabledHigh = colours[2];
        fluent.ChromeDisabledLow = colours[6];
        fluent.ChromeWhite = colours[5];
        fluent.ChromeBlackHigh = colours[8];
        fluent.ChromeBlackMedium = colours[8];
        fluent.ChromeBlackMediumLow = colours[8];
        fluent.ChromeBlackLow = colours[8];
        fluent.ListLow = colours[7];
        fluent.ListMedium = colours[2];
        // Fields the theme draws keep brushes made from the first palette: give them the live ones.
        foreach (var state in new[] { "", "PointerOver", "Focused", "Pressed" })
        {
            app.Resources["TextControlBackground" + state] = app.Resources["WellBrush"];
            app.Resources["TextControlBorderBrush" + state] = app.Resources["LineBrush"];
            app.Resources["TextControlForeground" + state] = app.Resources["TextBrush"];
        }
        app.Resources["ScrollViewerScrollBarsSeparatorBackground"] = app.Resources["PanelBrush"];
    }

    private static DrawerState Side(DrawerSide side, double size, bool open, params TabGroupState[] groups) => new(side, groups, open, size);

    private static TabGroupState Group(double share, params string[] panels) => new([.. panels.Select(id => "core." + id)], "core." + panels[0], share);

    /// <summary>
    /// A: the Arduino's face at the top, the Control panel and the Console at the bottom. B: the same with the popup.
    /// C: the popup with buying refused.
    /// </summary>
    public static void Show(int scene)
    {
        if (_career is not { } career) return;
        Scene = (scene + Scenes.Length) % Scenes.Length;
        career.OnCareerOpened(new DrawerLayout([
            Side(DrawerSide.Left, 250, true, Group(2, "inventory"), Group(3, "tech-tree", "shop")),
            Side(DrawerSide.Right, 340, true, Group(1.5, "instruction"), Group(1, "editor", "datasheet")),
            Side(DrawerSide.Top, 300, true, Group(1, "face.arduino-mega")),
            Side(DrawerSide.Bottom, 380, true, Group(3.2, "control-panel"), Group(1, "console"))]));
        career.Drawers.ShowPanel("core.face.arduino-mega");
        career.Drawers.Activate("core.control-panel");
        Popup?.Dispose();
        Popup = Scene == 0 ? null : Offer(refused: Scene == 2);
        Changed?.Invoke();
    }

    /// <summary>An undo that needs a clock module: the slow one can be bought, the fast one is not for sale yet.</summary>
    private static CopyNeededViewModel Offer(bool refused)
    {
        var app = (App)Application.Current!;
        app.Mods.Parts.TryGet("core.clock-module", out var clock);
        var grade = refused ? "fast" : "slow";
        var step = new UndoStepDescription(UndoKeys.RemovePart, [EventArgument.Key("part", "core.part.clock-module")]);
        var needed = new CopyNeeded(UndoDirection.Undo, step, "core.clock-module", grade,
            new Money(refused ? 3000 : 1000), refused ? RejectionKeys.GradeNotAvailable : null);
        return new CopyNeededViewModel(needed, clock!.Data, app.Localizer, new Money(-1250), _ => Show(0), _ => Show(0));
    }

    private static void SeedConsole(ConsoleViewModel console)
    {
        var printed = typeof(ConsoleLine).GetMethod("Printed", BindingFlags.NonPublic | BindingFlags.Static)!;
        for (var i = 0; i < 40; i++)
            console.Lines.Add((ConsoleLine)printed.Invoke(null, [$"{0x8000 + i:X4}  {(i % 5 == 4 ? "W 6000" : "r     ")}  {(0xA9 + i * 7) & 0xFF:X2}"])!);
    }

    /// <summary>A demonstration career in a temporary folder: never the player's own.</summary>
    public static DataFolder Demo(string source)
    {
        var root = Path.Combine(Path.GetTempPath(), "6502-builder-PROTOTYPE-wipe-me", Guid.NewGuid().ToString("N"));
        var data = new DataFolder(root);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile("demo", "main"))!);
        File.Copy(Path.Combine(source, "workbenches", "main.json"), data.WorkbenchFile("demo", "main"));
        var career = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "career.json")))!;
        career["inventory"] = JsonNode.Parse("""[{"part":"core.wire","count":20},{"part":"core.led","count":3},{"part":"core.resistor-220","count":8},{"part":"core.74hc00","count":1},{"part":"core.push-button","count":2}]""");
        career["money"] = -1250;
        career["editorSource"] = "; Hello, one line\nPORTB = $6000\n        .org $8000\nreset:  LDA #%11111111\n        STA PORTB\n        LDX #0\nloop:   LDA text,X\n        BEQ halt\n        STAA PORTB\n        INX\n        JMP loop\nhalt:   JMP halt\ntext:   .asciiz \"Hello\"\n";
        career["editorOutOfDate"] = true;
        File.WriteAllText(data.CareerFile("demo"), career.ToJsonString());
        data.SaveSettings(data.LoadSettings() with { Language = "fr" });
        return data;
    }

    /// <summary>Opens the demonstration career, and with <c>--shots folder</c> renders the variants and quits.</summary>
    public static void Start(MainWindow window, string? shots, Action quit)
    {
        window.Opened += async (_, _) =>
        {
            if (((ShellViewModel)window.DataContext!).CurrentScreen is MainMenuViewModel menu) menu.ContinueCommand.Execute(null);
            await Task.Delay(2500);
            if (((ShellViewModel)window.DataContext!).CurrentScreen is CareerViewModel career)
            {
                _career = career;
                career.Drawers.SetPanelContent(CorePanels.ControlPanel, new ControlPanelMock());
                foreach (var panel in CorePanels.All.Where(panel => !panel.Id.StartsWith("core.face."))) career.Drawers.ShowPanel(panel.Id);
                career.Instruction.Choose("core.hello-one-line");
                career.Datasheet.Choose("core.74hc00");
                career.IsPowered = true;
                if (career.Editor.Assembly is { } assembly) assembly.IsOpen = true;
                career.Editor.ShowAssemblyCommand.Execute(null);
                career.Editor.Assembly!.AssembleCommand.Execute(null);
                SeedConsole(career.Console);
                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                void Stage()
                {
                    // The meanings a player seldom sees together, forced on screen: nothing here is a rule of the game.
                    if (Messages)
                    {
                        career.Announcement.Show(new Message("core.ui.career.tech-unlocked", MessageArgument.Raw("tech", career.TechTree.Techs[1].Name)));
                        career.Refusal.Show(new Message("core.rejected.hole-occupied", MessageArgument.Raw("hole", "a12")));
                        career.UndoNotice.Show(new Message("core.ui.career.undone", MessageArgument.Message("step",
                            new Message("core.undo.step.place-part", MessageArgument.Key("part", "core.part.led")))));
                    }
                    else { career.Announcement.Hide(); career.Refusal.Hide(); career.UndoNotice.Hide(); }
                    career.TechTree.Techs[1].GetType().GetProperty("IsNew")!.SetValue(career.TechTree.Techs[1], true);
                    var items = _view?.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("inventory-item")).ToList() ?? [];
                    if (items.Count > 2) { items[1].Classes.Set("in-hand", true); items[2].Classes.Set("highlighted", true); }
                    if (_view is not null) MarkActive(_view);
                }
                timer.Tick += (_, _) => Stage();
                Changed += () => Dispatcher.UIThread.Post(Stage, DispatcherPriority.Background);
                Show(0);
                Stage();
                timer.Start();
                career.Workbench.ZoomToFitCommand.Execute(null);
            }
            if (shots is null) return;
            await Task.Delay(3000);
            Directory.CreateDirectory(shots);
            window.ShowBar(false);
            string[] names = ["c64", "ambre", "atelier"];
            foreach (var (name, scene, messages, palettes) in new (string, int, bool, int[])[]
            {
                ("facades", 0, false, [2, 0, 1]), ("notices", 0, true, [2, 0, 1]), ("popup", 1, false, [2, 0, 1]), ("popup-refuse", 2, false, [2]),
            })
            foreach (var palette in palettes)
            {
                Set(palette);
                Toggle(messages);
                Show(scene);
                await Task.Delay(500);
                _career!.Workbench.ZoomToFitCommand.Execute(null);
                foreach (var scroll in _view!.GetVisualDescendants().OfType<ScrollViewer>())
                    if (scroll.Name != "Scroller" || scroll.FindAncestorOfType<ConsoleView>() is null) scroll.Offset = default;
                await Task.Delay(1500);
                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
                var size = window.ClientSize;
                using var bitmap = new RenderTargetBitmap(new PixelSize((int)size.Width, (int)size.Height), new Vector(96, 96));
                bitmap.Render(window);
                bitmap.Save(Path.Combine(shots, $"{name}-{names[palette]}.png"), new PngBitmapEncoderOptions());
            }
            quit();
        };
    }
}
