// PROTOTYPE, to throw away (#320): three strategies for the colours that carry a meaning x three palettes, on the real career
// screen in form A, switched live (F7 strategy, F8 palette, F9 symbols, F10 messages).
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Localization;
using RetroComputer.View.Screens;
using RetroComputer.Game.Persistence;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.View.Prototype;

public static class Look
{
    public static readonly string[] Forms = ["1  Caractères", "2  Pixels fins", "3  Gros pixels"];

    private static readonly string[] MeaningKeys =
        ["RefusalBrush", "RefusalEdgeBrush", "DebtBrush", "ErrorBrush", "AnnouncementBrush", "NewsEdgeBrush", "NewBrush", "SelectionBrush", "HighlightBrush",
         "LinkBrush", "ConsoleBrush", "SuccessBrush", "WarningBrush", "WarningBackBrush", "DisabledBrush",
         "MnemonicBrush", "OperandBrush", "LabelBrush", "DirectiveBrush", "NumberBrush", "StringBrush", "CommentBrush", "AddressBrush", "CpuAddressBrush"];

    // refusal back, refusal edge, debt, error, news back, news edge, new, selection, highlight, link, console, success, warning, warning back, disabled,
    // mnemonic, operand, label, directive, number, string, comment, address, cpu address. By strategy, then palette (C64, Ambre, Atelier).
    private static readonly string[] Fixed =
        ["#3A1518", "#E8605A", "#FF7A70", "#FF7A70", "#14283A", "#5AA8E8", "#5AA8E8", "#5AA8E8", "#F0B030", "#6CB4FF", "#33FF66", "#4CD964", "#F0B030", "#3A3220", "#7E7E84",
         "#6CB6FF", "#D4D4D4", "#E0C060", "#C586C0", "#B5CEA8", "#CE9178", "#8A8F98", "#8A8F98", "#6A8FB8"];
    private static readonly string[][][] Meanings =
    [
        [Fixed, Fixed, Fixed],
        [
            ["#3A1630", "#F07080", "#FF8A90", "#FF8A90", "#143048", "#8AE0E6", "#8AE0E6", "#D9D6FF", "#FFA860", "#8AE0E6", "#9AE29B", "#9AE29B", "#FFA860", "#33233A", "#6660A8",
             "#8AE0E6", "#D9D6FF", "#EDF171", "#E0A0F0", "#9AE29B", "#FFB080", "#8A84C8", "#8A84C8", "#A29CE0"],
            ["#3A120A", "#FF6A4A", "#FF7A5C", "#FF7A5C", "#16281C", "#8FC8B8", "#8FC8B8", "#F5DDB0", "#FFFF70", "#8FC8B8", "#FFB000", "#B8D060", "#FFFF70", "#33270F", "#80632F",
             "#FFB000", "#F5DDB0", "#FFE9A0", "#E89070", "#B8D060", "#8FC8B8", "#9A7A40", "#9A7A40", "#BE9650"],
            ["#33191A", "#D9655B", "#F08070", "#F08070", "#18282E", "#6FB3C8", "#6FB3C8", "#E6E4DC", "#F0A040", "#7FC4DA", "#8FD08A", "#8FD08A", "#F0A040", "#33291A", "#6E7076",
             "#7FC4DA", "#E6E4DC", "#E0C060", "#C79AC8", "#A9CFA0", "#D9A080", "#84878E", "#84878E", "#A8A9AC"],
        ],
        [
            ["#1C1B3A", "#FF7A84", "#FF7A84", "#FF7A84", "#1C1B3A", "#EDF171", "#EDF171", "#D9D6FF", "#EDF171", "#EDF171", "#D9D6FF", "#EDF171", "#EDF171", "#1C1B3A", "#6660A8",
             "#EDF171", "#D9D6FF", "#A29CE0", "#A29CE0", "#D9D6FF", "#D9D6FF", "#7C70DA", "#7C70DA", "#A29CE0"],
            ["#19140C", "#FF6A4A", "#FF6A4A", "#FF6A4A", "#19140C", "#FFB000", "#FFB000", "#F5DDB0", "#FFB000", "#FFB000", "#FFB000", "#FFB000", "#FFB000", "#19140C", "#80632F",
             "#FFB000", "#F5DDB0", "#BE9650", "#BE9650", "#F5DDB0", "#F5DDB0", "#A8741A", "#A8741A", "#BE9650"],
            ["#212224", "#E8705F", "#E8705F", "#E8705F", "#212224", "#E0C060", "#E0C060", "#E6E4DC", "#E0C060", "#E0C060", "#E6E4DC", "#E0C060", "#E0C060", "#212224", "#6E7076",
             "#E0C060", "#E6E4DC", "#A8A9AC", "#A8A9AC", "#E6E4DC", "#E6E4DC", "#84878E", "#84878E", "#A8A9AC"],
        ],
    ];

    // #322: three main menus, and the light scan lines over them.
    public static readonly string[] Menus = ["1a  Carrières dessous", "1b  Carrières à part"];
    public static int Menu { get; private set; }
    public static bool Scan { get; private set; }
    public static string PaletteName => Palettes[Palette][3..];
    public static void SetMenu(int menu) { Menu = (menu + Menus.Length) % Menus.Length; Changed?.Invoke(); }
    public static void SetScan(bool scan) { Scan = scan; Changed?.Invoke(); }

    public static bool Symbols { get; private set; }
    public static bool Messages { get; private set; } = true;
    private static CareerView? _view;

    public static void Toggle(bool symbols, bool messages) { Symbols = symbols; Messages = messages; Changed?.Invoke(); }
    public static readonly string[] Palettes = ["1  C64", "2  Ambre", "3  Atelier"];

    // panel, strip, edge, line, accent, text, muted, tab hover, well, backdrop, light bevel, dark bevel, ink (text on accent or line)
    private static readonly string[][] Colours =
    [
        ["#1C1B3A", "#131228", "#3B3A78", "#7C70DA", "#EDF171", "#D9D6FF", "#A29CE0", "#2A2956", "#100F22", "#131228", "#5B57B0", "#0A0916", "#131228"],
        ["#19140C", "#0F0C07", "#4A3512", "#A8741A", "#FFB000", "#F5DDB0", "#BE9650", "#2C2212", "#0B0905", "#0F0C07", "#6E5020", "#060402", "#140F06"],
        ["#212224", "#161718", "#43454A", "#84878E", "#E0C060", "#E6E4DC", "#A8A9AC", "#303236", "#121314", "#161718", "#5C5F66", "#0B0C0D", "#161718"],
    ];

    private static readonly string[] Keys =
        ["PanelBrush", "StripBrush", "EdgeBrush", "LineBrush", "AccentBrush", "TextBrush", "MutedBrush", "TabHoverBrush", "WellBrush", "BackdropBrush", "LightBrush", "DarkBrush", "InkBrush"];

    public static string[] ColoursOf(int palette) => Colours[palette];

    public static int Form { get; private set; }
    public static int Palette { get; private set; }
    
    public static event Action? Changed;

    public static void Set(int form, int palette)
    {
        Form = (form + Forms.Length) % Forms.Length;
        Palette = (palette + Palettes.Length) % Palettes.Length;
        Apply();
        // Text already laid out keeps the colour it was drawn with: ask for it again.
        foreach (var visual in _view?.GetVisualDescendants().ToList() ?? [])
        {
            if (visual is AvaloniaEdit.Rendering.TextView code) code.Redraw();
            visual.InvalidateVisual();
        }
        Changed?.Invoke();
    }

    /// <summary>Marks a view with the current form, so its styles pick it.</summary>
    public static void Mark(Control view)
    {
        view.Classes.Set("form-a", true);
        for (var i = 0; i < Forms.Length; i++) view.Classes.Set("sens-" + (i + 1), i == 1);
        view.Classes.Set("symbols", Symbols);
        if (view is CareerView career) _view = career;
    }

    public static void Apply()
    {
        var app = Application.Current!;
        var colours = Colours[Palette].Select(Color.Parse).ToArray();
        for (var i = 0; i < Keys.Length; i++) ((SolidColorBrush)app.Resources[Keys[i]]!).Color = colours[i];
        ((SolidColorBrush)app.Resources["TabActiveBrush"]!).Color = colours[7];
        for (var i = 0; i < MeaningKeys.Length; i++) ((SolidColorBrush)app.Resources[MeaningKeys[i]]!).Color = Color.Parse(Meanings[1][Palette][i]);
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
// Fields and scroll bars keep brushes made from the first palette: give them the live ones.
        foreach (var state in new[] { "", "PointerOver", "Focused", "Pressed" })
        {
            foreach (var kind in new[] { "TextControl", "ComboBox", "RepeatButton" })
            {
                app.Resources[kind + "Background" + state] = app.Resources["WellBrush"];
                app.Resources[kind + "BorderBrush" + state] = app.Resources["LineBrush"];
                app.Resources[kind + "Foreground" + state] = app.Resources["TextBrush"];
            }
            app.Resources["ScrollBarThumbFill" + state] = app.Resources["LineBrush"];
        }
        app.Resources["ScrollBarPanningThumbBackground"] = app.Resources["LineBrush"];
    }

    /// <summary>The arrow of each drop-down list, in place of the theme's.</summary>
    private static void Arrows()
    {
        foreach (var arrow in _view?.GetVisualDescendants().OfType<PathIcon>().Where(icon => icon.Name == "DropDownGlyph" && icon.IsVisible).ToList() ?? [])
        {
            if (arrow.Parent is not Grid grid) continue;
            var icon = new Icon { Kind = "down", IsHitTestVisible = false, Margin = new Thickness(0, 0, 10, 0), Foreground = (IBrush)Application.Current!.Resources["AccentBrush"]!,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
            Grid.SetColumn(icon, Grid.GetColumn(arrow));
            grid.Children.Add(icon);
            arrow.IsVisible = false;
        }
    }

    /// <summary>A demonstration career in a temporary folder: never the player's own.</summary>
    public static DataFolder Demo(string source)
    {
        var root = Path.Combine(Path.GetTempPath(), "6502-builder-PROTOTYPE-wipe-me", Guid.NewGuid().ToString("N"));
        var data = new DataFolder(root);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile("career-3", "main"))!);
        File.Copy(Path.Combine(source, "workbenches", "main.json"), data.WorkbenchFile("career-3", "main"));
        var career = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "career.json")))!;
        career["inventory"] = JsonNode.Parse("""[{"part":"core.wire","count":20},{"part":"core.led","count":3},{"part":"core.resistor-220","count":8},{"part":"core.74hc00","count":1},{"part":"core.push-button","count":2}]""");
        career["money"] = -1250;
        career["editorSource"] = "; Hello, one line\nPORTB = $6000\n        .org $8000\nreset:  LDA #%11111111\n        STA PORTB\n        LDX #0\nloop:   LDA text,X\n        BEQ halt\n        STAA PORTB\n        INX\n        JMP loop\nhalt:   JMP halt\ntext:   .asciiz \"Hello\"\n";
        career["editorOutOfDate"] = true;
        career["drawers"] = JsonNode.Parse("""
        [
          {"side":"Left","isOpen":true,"size":300,"groups":[
            {"panels":["core.inventory"],"activePanel":"core.inventory","share":2},
            {"panels":["core.tech-tree","core.shop"],"activePanel":"core.tech-tree","share":3}]},
          {"side":"Right","isOpen":true,"size":470,"groups":[
            {"panels":["core.instruction"],"activePanel":"core.instruction","share":1},
            {"panels":["core.editor","core.datasheet"],"activePanel":"core.editor","share":1}]},
          {"side":"Top","isOpen":false,"size":220,"groups":[{"panels":["core.face.arduino-mega","core.face.programmer"],"activePanel":"core.face.arduino-mega","share":1}]},
          {"side":"Bottom","isOpen":true,"size":210,"groups":[
            {"panels":["core.opcode-sheet","core.console"],"activePanel":"core.opcode-sheet","share":3},
            {"panels":["core.calculator"],"activePanel":"core.calculator","share":2}]}
        ]
        """);
        File.WriteAllText(data.CareerFile("career-3"), career.ToJsonString());
        // Other careers for the menu's list: two older ones, one from a newer game.
        void Other(string id, string savedAt, int? version)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(id, "main"))!);
            File.Copy(Path.Combine(source, "workbenches", "main.json"), data.WorkbenchFile(id, "main"));
            career["savedAt"] = savedAt;
            if (version is { } v) career["schemaVersion"] = v;
            File.WriteAllText(data.CareerFile(id), career.ToJsonString());
        }
        Other("career-2", "2026-12-12T21:14:00+00:00", null);
        Other("career-1", "2026-11-29T18:40:00+00:00", null);
        Other("career-4", "2026-12-20T18:40:00+00:00", 999);
        data.SaveSettings(data.LoadSettings() with { Language = "fr" });
        return data;
    }

    /// <summary>Opens the demonstration career, and with <c>--shots folder</c> renders the nine combinations and quits.</summary>
    public static void Start(MainWindow window, string? shots, Action quit)
    {
        window.Opened += async (_, _) =>
        {
            var shell = (ShellViewModel)window.DataContext!;
            if (shots is not null)
            {
                await MenuShots(window, shots);
                if (Environment.GetEnvironmentVariable("MENU_ONLY") is not null) { quit(); return; }
                ((MainMenuViewModel)shell.CurrentScreen).ContinueCommand.Execute(null);
            }
            else while (shell.CurrentScreen is not CareerViewModel) await Task.Delay(200);
            await Task.Delay(2500);
            if (((ShellViewModel)window.DataContext!).CurrentScreen is CareerViewModel career)
            {
                career.Instruction.Choose("core.hello-one-line");
                career.IsPowered = true;
                career.Editor.ShowAssemblyCommand.Execute(null);
                career.Editor.Assembly!.AssembleCommand.Execute(null);
                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                void Stage()
                {
                    Arrows();
                    // The meanings a player seldom sees together, forced on screen: nothing here is a rule of the game.
                    if (Messages)
                    {
                        career.Announcement.Show(new Message("core.ui.career.tech-unlocked", MessageArgument.Raw("tech", career.TechTree.Techs[1].Name)));
                        career.Refusal.Show(new Message("core.rejected.hole-occupied", MessageArgument.Raw("hole", "a12")));
                    }
                    else { career.Announcement.Hide(); career.Refusal.Hide(); }
                    career.TechTree.Techs[1].GetType().GetProperty("IsNew")!.SetValue(career.TechTree.Techs[1], true);
                    var items = _view?.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("inventory-item")).ToList() ?? [];
                    if (items.Count > 2) { items[1].Classes.Set("in-hand", true); items[2].Classes.Set("highlighted", true); }
                }
                timer.Tick += (_, _) => Stage();
                Changed += Stage;
                Stage();
                timer.Start();
                career.Workbench.ZoomToFitCommand.Execute(null);
            }
            if (shots is null) return;
            await Task.Delay(4000);
            Directory.CreateDirectory(shots);
            window.ShowBar(false);
            for (var palette = 0; palette < 3; palette++)
            {
                Set(2, palette);
                Toggle(true, false);
                await Task.Delay(700);
                Shot(window, shots, $"carriere-{Files[palette]}");
            }
            quit();
        };
    }

    private static readonly string[] Files = ["c64", "ambre", "atelier"];

    private static void Shot(MainWindow window, string folder, string name)
    {
        var size = window.ClientSize;
        using var bitmap = new RenderTargetBitmap(new PixelSize((int)size.Width, (int)size.Height), new Vector(96, 96));
        bitmap.Render(window);
        bitmap.Save(Path.Combine(folder, name + ".png"), new PngBitmapEncoderOptions());
    }

    private static async Task MenuShots(MainWindow window, string folder)
    {
        Directory.CreateDirectory(folder);
        window.ShowBar(false);
        var view = window.GetVisualDescendants().OfType<MainMenuView>().First();
        async Task Take(int menu, string page, string name)
        {
            SetMenu(menu);
            view.Open(page);
            await Task.Delay(250);
            Shot(window, folder, name);
        }
        for (var palette = 0; palette < 3; palette++)
        {
            Set(2, palette);
            await Take(0, "main", $"tour2-1a-{Files[palette]}");
            await Take(1, "main", $"tour2-1b-{Files[palette]}");
            await Take(1, "careers", $"tour2-carrieres-{Files[palette]}");
            await Take(1, "options", $"tour2-options-{Files[palette]}");
        }
        var (width, height) = (window.Width, window.Height);
        (window.Width, window.Height) = (800, 500);
        await Task.Delay(400);
        await Take(0, "main", "tour2-petit-1a");
        await Take(1, "main", "tour2-petit-1b");
        await Take(1, "careers", "tour2-petit-carrieres");
        await Take(1, "options", "tour2-petit-options");
        (window.Width, window.Height) = (width, height);
        view.Open("main");
        await Task.Delay(400);
    }
}
