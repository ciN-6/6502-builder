using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game.Persistence;
using RetroComputer.Mods.Core;
using RetroComputer.Mods.Core.Cpu;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The two captures on E that the explanation of <em>Waiting on the LCD</em> has the player compare, taken in the real window
/// with the pointer, in each language: first with 750 <c>nop</c> in each subroutine of the LCD, the oscilloscope still set as
/// <em>A clean 1 MHz clock</em> leaves it and set as the steps say, then the reference build, which waits for the Busy flag.
/// The probe is already on E: in the reference builds the RAM's breadboard lies over the column the explanation names.
/// </summary>
public sealed class WaitingOnLcdViewTests : IDisposable
{
    private const int ResetButton = 6, Rom = 90, Lcd = 700, OscilloscopeId = 900_100;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    private MainWindow _window = null!;
    private CareerViewModel _career = null!;

    private WorkbenchViewModel Workbench => _career.Workbench;

    public void Dispose()
    {
        CurrentApp.Localizer.Language = "en";
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaTheory]
    [InlineData("en", "651.04 Hz")]
    [InlineData("fr", "651,04 Hz")]
    public void With_750_nop_the_oscilloscope_set_as_the_steps_say_reads_a_pulse_on_E_every_1_5_ms(string language, string frequency)
    {
        using var logic = Open(language, NopProgram(750));

        // Step 7: the settings, from those A clean 1 MHz clock leaves.
        OpenPanel(CorePanels.OscilloscopeFace);
        for (var position = 6; position <= 20; position++)
            Press("TimeBaseUp", "timebase", position);
        Press("ModeSingle", "trigger-mode", Oscilloscope.Single);

        // Step 8.
        CaptureAReset();

        Assert.StartsWith($"CH1  {frequency}  ", Measures(), StringComparison.Ordinal);
        Screenshots.Save(_window, $"428-nop-{language}.png");
        _window.Close();
    }

    [AvaloniaTheory]
    [InlineData("en", "Waiting on the LCD", "A message in memory")]
    [InlineData("fr", "Attendre le LCD", "Un message en mémoire")]
    public void With_the_Busy_flag_the_tech_succeeds_and_the_capture_on_E_is_taken(string language, string tech, string next)
    {
        using var logic = Open(language, program: null);

        OpenPanel(CorePanels.OscilloscopeFace);
        CaptureAReset();

        // The notice of the success, which names the tech and the one it unlocks.
        Assert.Contains(
            _window.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text is not null && text.Text.Contains(tech, StringComparison.Ordinal)
                && text.Text.EndsWith(next, StringComparison.Ordinal));
        Assert.StartsWith("CH1  21", Measures(), StringComparison.Ordinal);
        Screenshots.Save(_window, $"428-busy-{language}.png");
        CloseDrawers();
        Workbench.ZoomToFitCommand.Execute(null);
        Render();
        Screenshots.Save(_window, $"428-message-{language}.png");
        _window.Close();
    }

    /// <summary>Power on, a reset, ARM, and a reset again, the capture taken and held.</summary>
    private void CaptureAReset()
    {
        Click(_window, Find<Avalonia.Controls.Primitives.ToggleButton>(_window, "PowerSwitch"));
        Settle(0.1);
        Reset();
        var face = _window.GetVisualDescendants().OfType<OscilloscopeView>().Single();
        Click(_window, Find<Button>(face, "ArmButton"));
        Settle(0.1);
        Reset();
        Until(() => Workbench.Layout.Part(Lcd) is not null && Measures().Contains("Hz", StringComparison.Ordinal));
    }

    /// <summary>The reference build; with a program of its own, the oscilloscope still set as the clean-clock build has it.</summary>
    private SteppedLogic Open(string language, string? program)
    {
        var data = new DataFolder(_folder);
        var builds = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds");
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile("waiting-on-lcd", "main"))!);
        File.Copy(Path.Combine(builds, "waiting-on-lcd", "career.json"), data.CareerFile("waiting-on-lcd"));
        JsonNode Built(string build) => JsonNode.Parse(File.ReadAllText(Path.Combine(builds, build, "workbenches", "main.json")))!;
        var workbench = Built("waiting-on-lcd");
        if (program is not null)
        {
            var assembled = W65C02S.Assembler.Assemble(program);
            Assert.Empty(assembled.Errors);
            var rom = workbench["parts"]!.AsArray().Single(part => (int)part!["id"]! == Rom)!;
            var content = new byte[32 * 1024];
            assembled.Bytes.CopyTo(content.AsSpan(assembled.Origin - 0x8000));
            rom["content"] = Convert.ToBase64String(content);
            rom["source"] = program;
            workbench["controls"] = Built("clean-clock")["controls"]!.DeepClone();
        }
        File.WriteAllText(data.WorkbenchFile("waiting-on-lcd", "main"), workbench.ToJsonString());

        CurrentApp.Localizer.Language = language;
        var logic = new SteppedLogic(data);
        _window = CurrentApp.CreateMainWindow(logic, data);
        _window.Width = 1600;
        _window.Height = 1000;
        _window.Show();
        Click(_window, Find<Button>(_window, "ContinueButton"));
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        _career = Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);
        Until(() => Workbench.Layout.Part(Lcd) is not null && Workbench.Layout.Part(OscilloscopeId) is not null);
        CloseDrawers();
        return logic;
    }

    /// <summary>The program of the build of <em>A clean 1 MHz clock</em> without the full block, the nop in each subroutine.</summary>
    private static string NopProgram(int count)
    {
        var file = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", "clean-clock", "workbenches", "main.json");
        var source = (string)JsonNode.Parse(File.ReadAllText(file))!["parts"]!.AsArray().Single(part => (int)part!["id"]! == Rom)!["source"]!;
        var nops = string.Concat(Enumerable.Repeat("  nop\n", count));
        return source.ReplaceLineEndings("\n")
            .Replace("  lda #$00\n  sta PORTB\n  lda #$ff\n  jsr print_char\n\n", "", StringComparison.Ordinal)
            .Replace("lcd_instruction:\n", "lcd_instruction:\n" + nops, StringComparison.Ordinal)
            .Replace("print_char:\n", "print_char:\n" + nops, StringComparison.Ordinal);
    }

    private void CloseDrawers()
    {
        _career.Drawers.Left.IsOpen = false;
        _career.Drawers.Right.IsOpen = false;
        _career.Drawers.Top.IsOpen = false;
        _career.Drawers.Bottom.IsOpen = false;
        Settle(0.1);
    }

    private void Reset()
    {
        var button = Workbench.Layout.Part(ResetButton)!;
        Assert.True(Workbench.PressControl(button.Origin + PushButtonDrawing.ActuatorBounds.Centre));
        // Short: at 1 MHz each tenth of a second is a hundred thousand cycles to run.
        Settle(0.05);
        Workbench.ReleaseControl();
        Settle(0.1);
    }

    private void OpenPanel(string id)
    {
        var (drawer, tab) = _window.GetVisualDescendants().OfType<DrawerView>()
            .Select(drawer => (drawer, Tab(drawer, id))).First(pair => pair.Item2 is not null);
        var model = (DrawerViewModel)drawer.DataContext!;
        if (!model.IsOpen || model.ActiveTab?.Id != id)
            Click(_window, tab!);
        Until(() => model.IsOpen);
        model.Resize(700);
        Settle(0.1);
    }

    private void Press(string button, string control, int value)
    {
        var face = _window.GetVisualDescendants().OfType<OscilloscopeView>().Single();
        Click(_window, Find<Button>(face, button));
        Until(() => Workbench.Layout.Part(OscilloscopeId)!.Part.ControlValues[Oscilloscope.Data.ControlIndex(control)] == value);
    }

    private string Measures() =>
        _window.GetVisualDescendants().OfType<OscilloscopeView>().SelectMany(view => view.GetVisualDescendants().OfType<TextBlock>())
            .Where(text => text.IsEffectivelyVisible && text.Text is not null).Select(text => text.Text!)
            .FirstOrDefault(text => text.StartsWith("CH1  ", StringComparison.Ordinal)) ?? "";
}
