// PROTOTYPE, to throw away (#313): three forms x three palettes on the real career screen, switched live (F7, F8).
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using RetroComputer.Game.Persistence;
using RetroComputer.Presentation.Screens;

namespace RetroComputer.View.Prototype;

public static class Look
{
    public static readonly string[] Forms = ["A  Cadres", "B  Barres", "C  Fenêtres", "D  Cadres + onglets"];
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

    public static int Form { get; private set; }
    public static int Palette { get; private set; }
    public static string FormClass => "form-" + "abcd"[Form];
    public static event Action? Changed;

    public static void Set(int form, int palette)
    {
        Form = (form + Forms.Length) % Forms.Length;
        Palette = (palette + Palettes.Length) % Palettes.Length;
        Apply();
        Changed?.Invoke();
    }

    /// <summary>Marks a view with the current form, so its styles pick it.</summary>
    public static void Mark(Control view)
    {
        foreach (var name in "abcd") view.Classes.Set("form-" + name, "form-" + name == FormClass);
    }

    public static void Apply()
    {
        var app = Application.Current!;
        var colours = Colours[Palette].Select(Color.Parse).ToArray();
        for (var i = 0; i < Keys.Length; i++) ((SolidColorBrush)app.Resources[Keys[i]]!).Color = colours[i];
        ((SolidColorBrush)app.Resources["TabActiveBrush"]!).Color = colours[7];
        ((SolidColorBrush)app.Resources["SelectionBrush"]!).Color = colours[3];
        ((SolidColorBrush)app.Resources["HighlightBrush"]!).Color = colours[4];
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

    /// <summary>A demonstration career in a temporary folder: never the player's own.</summary>
    public static DataFolder Demo(string source)
    {
        var root = Path.Combine(Path.GetTempPath(), "6502-builder-PROTOTYPE-wipe-me", Guid.NewGuid().ToString("N"));
        var data = new DataFolder(root);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile("demo", "main"))!);
        File.Copy(Path.Combine(source, "workbenches", "main.json"), data.WorkbenchFile("demo", "main"));
        var career = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "career.json")))!;
        career["inventory"] = JsonNode.Parse("""[{"part":"core.wire","count":20},{"part":"core.led","count":3},{"part":"core.resistor-220","count":8},{"part":"core.74hc00","count":1},{"part":"core.push-button","count":2}]""");
        career["drawers"] = JsonNode.Parse("""
        [
          {"side":"Left","isOpen":true,"size":300,"groups":[
            {"panels":["core.inventory"],"activePanel":"core.inventory","share":2},
            {"panels":["core.shop"],"activePanel":"core.shop","share":3}]},
          {"side":"Right","isOpen":true,"size":470,"groups":[
            {"panels":["core.instruction","core.tech-tree"],"activePanel":"core.instruction","share":1},
            {"panels":["core.editor","core.calculator","core.datasheet"],"activePanel":"core.editor","share":1}]},
          {"side":"Top","isOpen":false,"size":220,"groups":[{"panels":["core.face.arduino-mega","core.face.programmer"],"activePanel":"core.face.arduino-mega","share":1}]},
          {"side":"Bottom","isOpen":true,"size":210,"groups":[
            {"panels":["core.console"],"activePanel":"core.console","share":3},
            {"panels":["core.opcode-sheet"],"activePanel":"core.opcode-sheet","share":2}]}
        ]
        """);
        File.WriteAllText(data.CareerFile("demo"), career.ToJsonString());
        data.SaveSettings(data.LoadSettings() with { Language = "fr" });
        return data;
    }

    /// <summary>Opens the demonstration career, and with <c>--shots folder</c> renders the nine combinations and quits.</summary>
    public static void Start(MainWindow window, string? shots, Action quit)
    {
        window.Opened += async (_, _) =>
        {
            if (((ShellViewModel)window.DataContext!).CurrentScreen is MainMenuViewModel menu) menu.ContinueCommand.Execute(null);
            await Task.Delay(2500);
            if (((ShellViewModel)window.DataContext!).CurrentScreen is CareerViewModel career)
            {
                career.Instruction.Choose("core.hello-one-line");
                career.IsPowered = true;
                career.Workbench.ZoomToFitCommand.Execute(null);
            }
            if (shots is null) return;
            await Task.Delay(4000);
            Directory.CreateDirectory(shots);
            window.ShowBar(false);
            var onlyLast = Environment.GetEnvironmentVariable("LOOK_LAST") is not null;
            for (var form = onlyLast ? 3 : 0; form < Forms.Length; form++)
            for (var palette = 0; palette < 3; palette++)
            {
                Set(form, palette);
                await Task.Delay(1500);
                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
                var size = window.ClientSize;
                using var bitmap = new RenderTargetBitmap(new PixelSize((int)size.Width, (int)size.Height), new Vector(96, 96));
                bitmap.Render(window);
                bitmap.Save(Path.Combine(shots, $"{"ABCD"[form]}{palette + 1}.png"), new PngBitmapEncoderOptions());
            }
            quit();
        };
    }
}
