using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The explanation of <em>A message in memory</em>, followed in the real window in each language: from the program of
/// <em>Waiting on the LCD</em>, the listings the Tech panel shows put in the Editor, assembled, written in the EEPROM in
/// the programmer's socket, and the LCD read after a reset, first with no space, then with the line filled.
/// </summary>
public sealed class MessageInMemoryViewTests : IDisposable
{
    private const int ResetButton = 6, Rom = 90, Programmer = 990, Lcd = 700;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private readonly LcdRecorder _screen = new();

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
    [InlineData("en", "A message in memory")]
    [InlineData("fr", "Un message en mémoire")]
    public void The_listings_of_the_explanation_give_the_screens_it_announces(string language, string tech)
    {
        using var logic = Open(language, out var program);

        _career.Instruction.Choose("core.message-in-memory");
        _career.Drawers.OpenPanel(CorePanels.Instruction);
        _career.Drawers.Right.Resize(560);
        Render();
        var listings = _window.GetVisualDescendants().OfType<InstructionPanelView>().Single()
            .GetVisualDescendants().OfType<AvaloniaEdit.TextEditor>().Select(editor => editor.Text.Replace("\r\n", "\n").TrimEnd('\n') + "\n").ToList();
        Assert.Equal(3, listings.Count);
        Screenshots.Save(_window, $"429-explanation-{language}.png");
        Find<ScrollViewer>(_window.GetVisualDescendants().OfType<InstructionPanelView>().Single(), "Scroller").ScrollToEnd();
        Render();
        Screenshots.Save(_window, $"429-explanation-end-{language}.png");
        CloseDrawers();

        // Steps 1 to 3: the loop in place of the sends, the short text under jmp loop.
        var from = program.IndexOf("  lda #\"H\"\n", StringComparison.Ordinal);
        var to = program.IndexOf("loop:\n  jmp loop\n\n", StringComparison.Ordinal);
        string With(string text) => program[..from] + listings[0] + "\nloop:\n  jmp loop\n\n" + text + "\n" + program[(to + "loop:\n  jmp loop\n\n".Length)..];

        Burn(With(listings[1]));
        Assert.Equal(("6502Buil", ""), (_screen.First, _screen.Second));
        Screenshots.Save(_window, $"429-short-{language}.png");
        Power();

        // Steps 4 and 5: the first line filled.
        Burn(With(listings[2]));
        Assert.Equal(("6502", "Builder"), (_screen.First, _screen.Second));
        // The notice of the success, which names the tech.
        Until(() => _window.GetVisualDescendants().OfType<TextBlock>().Any(
            text => text.IsEffectivelyVisible && text.Text is not null && text.Text.EndsWith(tech, StringComparison.Ordinal)));
        CloseDrawers();
        Workbench.ZoomToFitCommand.Execute(null);
        Render();
        Screenshots.Save(_window, $"429-message-{language}.png");
        _window.Close();
    }

    /// <summary>The source in the Editor, assembled and written in the EEPROM, then power on and a reset, from power off.</summary>
    private void Burn(string source)
    {
        _career.Drawers.OpenPanel(CorePanels.Editor);
        Render();
        Until(() => _window.GetVisualDescendants().OfType<AssemblyView>().Any(view => view.IsEffectivelyVisible));
        var view = _window.GetVisualDescendants().OfType<AssemblyView>().Single();
        Find<AvaloniaEdit.TextEditor>(view, "Source").Text = source;
        Render();
        var assembly = _career.Editor.Assembly!;
        Click(_window, Find<Button>(view, "AssembleButton"));
        Until(() => assembly.IsAssembled && !assembly.IsOutOfDate);
        Assert.Empty(assembly.Errors);
        CloseDrawers();

        OpenPanel(CorePanels.ControlPanel);
        Until(() => _window.GetVisualDescendants().OfType<ControlSocketView>().Any(view => view.IsEffectivelyVisible));
        var socket = _window.GetVisualDescendants().OfType<ControlSocketView>().First(view => view.IsEffectivelyVisible);
        Click(_window, Find<Button>(_window, "ZoomToFitButton"));
        Render();
        var chip = Workbench.Layout.Part(Rom)!;
        var pin = chip.Pins[0];
        // Wires cover the whole body of the EEPROM on this build: it is grabbed by its id, then let go on the socket.
        Assert.True(Workbench.GrabPlaced(Rom));
        Workbench.DropGrabbedOnSocket(Programmer);
        Until(() => Workbench.Layout.Part(Rom)!.Part.Part.Socket == Programmer);
        Render();
        Click(_window, Find<Button>(socket, "WriteButton"));
        Settle(0.5);
        // Back to its holes, pin 1 where it was.
        var held = Workbench.Layout.Part(Rom)!;
        Drag(_window, Centre(_window, Find<Border>(socket, "Chip")), OnScreen(pin + (held.Bounds.Centre - held.Origin)));
        Until(() => Workbench.Layout.Part(Rom) is { Part.Part.Socket: null } back && back.Pins[0] == pin);
        CloseDrawers();

        Power();
        var button = Workbench.Layout.Part(ResetButton)!;
        Assert.True(Workbench.PressControl(button.Origin + PushButtonDrawing.ActuatorBounds.Centre));
        // Short: at 1 MHz each tenth of a second is a hundred thousand cycles to run.
        Settle(0.05);
        Workbench.ReleaseControl();
        Settle(0.2);
    }

    private void Power()
    {
        Click(_window, Find<ToggleButton>(_window, "PowerSwitch"));
        Settle(0.1);
    }

    /// <summary>The build of Waiting on the LCD, a programmer beside it, in the career that has just unlocked the tech.</summary>
    private SteppedLogic Open(string language, out string program)
    {
        var data = new DataFolder(_folder);
        var builds = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds");
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile("message-in-memory", "main"))!);
        File.Copy(Path.Combine(builds, "message-in-memory", "career.json"), data.CareerFile("message-in-memory"));
        var workbench = JsonNode.Parse(File.ReadAllText(Path.Combine(builds, "waiting-on-lcd", "workbenches", "main.json")))!;
        workbench["parts"]!.AsArray().Add(new JsonObject
        {
            ["id"] = Programmer, ["part"] = "core.programmer", ["shape"] = ShapeFingerprint.Of(Mods.Core.Programmer.Data),
            ["x"] = 7400, ["y"] = 0,
        });
        program = ((string)workbench["parts"]!.AsArray().Single(part => (int)part!["id"]! == Rom)!["source"]!).Replace("\r\n", "\n");
        File.WriteAllText(data.WorkbenchFile("message-in-memory", "main"), workbench.ToJsonString());

        CurrentApp.Localizer.Language = language;
        var logic = new SteppedLogic(data);
        _window = CurrentApp.CreateMainWindow(logic, data);
        _window.Width = 1600;
        _window.Height = 1000;
        _window.Show();
        _window.FrameLoop.Add(_screen);
        Click(_window, Find<Button>(_window, "ContinueButton"));
        Until(() => _window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        _career = Assert.IsType<CareerViewModel>(((ShellViewModel)_window.DataContext!).CurrentScreen);
        Until(() => Workbench.Layout.Part(Lcd) is not null && Workbench.Layout.Part(Programmer) is not null);
        CloseDrawers();
        return logic;
    }

    private void OpenPanel(string id)
    {
        var (drawer, tab) = _window.GetVisualDescendants().OfType<DrawerView>()
            .Select(drawer => (drawer, Tab(drawer, id))).First(pair => pair.Item2 is not null);
        var model = (DrawerViewModel)drawer.DataContext!;
        if (!model.IsOpen || model.ActiveTab?.Id != id)
            Click(_window, tab!);
        Until(() => model.IsOpen);
        model.Resize(420);
        Settle(0.1);
    }

    private void CloseDrawers()
    {
        _career.Drawers.Left.IsOpen = false;
        _career.Drawers.Right.IsOpen = false;
        _career.Drawers.Top.IsOpen = false;
        _career.Drawers.Bottom.IsOpen = false;
        Settle(0.1);
    }

    private Point OnScreen(PaintPoint point)
    {
        var layers = Find<Panel>(_window, "Layers");
        var scale = WorkbenchViewModel.PixelsPerMil;
        return layers.TranslatePoint(new Point(point.X * scale, point.Y * scale), _window)!.Value;
    }

    /// <summary>What the LCD's reading says at the last frame.</summary>
    private sealed class LcdRecorder : IFrameTarget
    {
        public string First { get; private set; } = "";

        public string Second { get; private set; } = "";

        public void OnSnapshot(Snapshot snapshot)
        {
            var part = snapshot.Topology.Parts.FirstOrDefault(each => each.Part.Id == Lcd);
            if (part is null || !snapshot.IsPowered || part.ReadingOffset + Lcd8x2.Reading.Size > snapshot.Readings.Length)
                return;
            var cells = snapshot.Readings.Slice(part.ReadingOffset + Lcd8x2.Reading.Offset("chars"), Lcd8x2.Columns * Lcd8x2.Rows);
            var text = new char[cells.Length];
            for (var cell = 0; cell < cells.Length; cell++)
                text[cell] = (char)cells[cell];
            First = new string(text, 0, Lcd8x2.Columns).TrimEnd();
            Second = new string(text, Lcd8x2.Columns, Lcd8x2.Columns).TrimEnd();
        }

        public void Advance(TimeSpan elapsed)
        {
        }
    }
}
