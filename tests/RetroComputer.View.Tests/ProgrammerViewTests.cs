using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Panels;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The programmer of <em>A ROM full of instructions</em> in the real window, with the core mod and the real logic thread:
/// a saved career with a breadboard, the 28C256 planted across its groove, the programmer beside it, and an Editor image
/// full of <c>$EA</c>.
/// </summary>
public sealed class ProgrammerViewTests : IDisposable
{
    private const string CareerId = "programmer";
    private const int Rom = 2, Programmer = 3;

    /// <summary>Where the programmer lies, to the right of the breadboard.</summary>
    private static readonly PaintPoint ProgrammerAt = new(6900, 200);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));
    private Window? _window;

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void The_chip_dragged_onto_the_programmer_goes_in_its_socket_its_face_opens_by_its_tab_and_writes_from_the_Editor()
    {
        var data = new DataFolder(_folder);
        SaveCareer(data);
        CareerViewModel career;
        using (var logic = CurrentApp.StartLogicThread(data))
        {
            var window = _window = CurrentApp.CreateMainWindow(logic, data);
            window.Width = 1600;
            window.Height = 1000;
            window.Show();

            Click(window, Find<Button>(window, "ContinueButton"));
            Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
            career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
            var workbench = career.Workbench;
            Until(() => workbench.Layout.Parts.Count == 3);
            Click(window, Find<Button>(window, "ZoomToFitButton"));
            Render();

            // The programmer placed makes its face useful: its tab waits in the top drawer, folded.
            Assert.Contains(career.Drawers.Top.Tabs, tab => tab.Id == CorePanels.ProgrammerFace);

            // Dragged by its body onto the programmer, the EEPROM goes into the socket, out of its holes.
            var rom = workbench.Layout.Part(Rom)!;
            Drag(window, OnScreen(rom.Bounds.Centre), OnScreen(workbench.Layout.Part(Programmer)!.Bounds.Centre));
            Until(() => workbench.Layout.Part(Rom)?.Part.Part.Socket == Programmer);
            var socketed = workbench.Layout.Part(Rom)!;
            Assert.Equal(ProgrammerAt + new PaintPoint(Mods.Core.Programmer.Socket.XMils, Mods.Core.Programmer.Socket.YMils), socketed.Origin);
            Assert.True(socketed.IsPlanted(1));

            // A click on the programmer, or on the chip in its socket, only selects it: the drawer stays folded.
            Click(window, OnScreen(workbench.Layout.Part(Programmer)!.Bounds.Centre + new PaintPoint(0, -600)));
            Until(() => workbench.Selected?.PlacedId == Programmer);
            Render();
            Assert.False(career.Drawers.Top.IsOpen);
            Click(window, OnScreen(socketed.Bounds.Centre));
            Until(() => workbench.Selected?.PlacedId == Rom);
            Render();
            Assert.False(career.Drawers.Top.IsOpen);

            // The player opens the face by its tab in the top drawer: the socket holds the EEPROM.
            Click(window, Tab(Find<DrawerView>(window, "TopDrawer"), CorePanels.ProgrammerFace)!);
            Until(() => career.Drawers.Top.IsOpen && career.Drawers.Top.ActiveTab?.Id == CorePanels.ProgrammerFace);
            var face = career.ProgrammerFace;
            Until(() => face.HasChip);
            Render();
            var faceView = window.GetVisualDescendants().OfType<ProgrammerFaceView>().Single();
            Assert.True(Find<Border>(faceView, "Chip").IsVisible);
            Assert.Equal("In the socket: 28C256 EEPROM, 32 KiB", Find<TextBlock>(faceView, "StatusText").Text);

            // "Write from Editor" writes the image into the chip.
            Click(window, Find<Button>(faceView, "WriteButton"));
            Render();

            // For the author's screenshot: the EEPROM in the socket and the face open above the workbench.
            Until(() => !career.Announcement.IsShown && !career.Refusal.IsShown, seconds: 10);
            Render();
            Screenshots.Save(window, "programmer.png");

            // Dragged from the socket back to its holes, pin 1 on f10, it goes back into the circuit with its bytes.
            var drop = Hole("f10") + (socketed.Bounds.Centre - socketed.Origin);
            Drag(window, OnScreen(socketed.Bounds.Centre), OnScreen(drop));
            Until(() => workbench.Layout.Part(Rom) is { Part.Part.Socket: null } part && part.Pins[0] == Hole("f10"));
            Until(() => !face.HasChip);
            window.Close();
        }

        // Quitting saved the career: the EEPROM back on the breadboard, holding the Editor's image.
        var saved = data.LoadCareer(CareerId, CurrentApp.Mods.Parts).MainWorkbench.Build;
        Assert.True(saved.TryGetPart(Rom, out var chip));
        Assert.Null(chip.Socket);
        Assert.All(saved.Content(Rom).ToArray(), value => Assert.Equal(0xEA, value));
    }

    /// <summary>
    /// A career with <em>A ROM full of instructions</em> unlocked: a breadboard, the EEPROM erased with pin 1 on f10, the
    /// programmer beside them, and the Editor's image full of <c>$EA</c>.
    /// </summary>
    private static void SaveCareer(DataFolder data)
    {
        var image = new byte[32768];
        Array.Fill(image, (byte)0xEA);
        var careerFile = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["mode"] = "career",
            ["savedAt"] = "2026-12-15T00:00:00+00:00",
            ["money"] = 13000,
            ["inventory"] = new JsonObject { ["core.wire"] = 80 },
            ["unlockedTechs"] = new JsonArray("core.hard-wired-nop", "core.rom-full-of-instructions"),
            ["equipmentGrades"] = new JsonObject { ["core.clock-module"] = "slow" },
            ["workbenches"] = new JsonArray("main"),
            ["editor"] = Convert.ToBase64String(image),
        };
        var pins = new JsonArray();
        for (var pin = 1; pin <= 28; pin++)
            pins.Add(new JsonObject { ["pin"] = pin, ["holder"] = 1, ["hole"] = pin <= 14 ? $"f{9 + pin}" : $"b{38 - pin}" });
        var origin = Hole("f10");
        var workbench = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["parts"] = new JsonArray(
                new JsonObject { ["id"] = 1, ["part"] = "core.breadboard", ["shape"] = ShapeFingerprint.Of(Breadboard.Data), ["x"] = 0, ["y"] = 0 },
                new JsonObject
                {
                    ["id"] = Rom, ["part"] = "core.at28c256", ["shape"] = ShapeFingerprint.Of(At28C256.Data),
                    ["x"] = (int)origin.X, ["y"] = (int)origin.Y, ["pins"] = pins,
                },
                new JsonObject
                {
                    ["id"] = Programmer, ["part"] = "core.programmer", ["shape"] = ShapeFingerprint.Of(Mods.Core.Programmer.Data),
                    ["x"] = (int)ProgrammerAt.X, ["y"] = (int)ProgrammerAt.Y,
                }),
            ["wires"] = new JsonArray(),
            ["controls"] = new JsonArray(),
        };
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        File.WriteAllText(data.CareerFile(CareerId), careerFile.ToJsonString());
        File.WriteAllText(data.WorkbenchFile(CareerId, "main"), workbench.ToJsonString());
    }

    private Point OnScreen(PaintPoint point)
    {
        var layers = Find<Panel>(_window!, "Layers");
        var (x, y) = (point.X * WorkbenchViewModel.PixelsPerMil, point.Y * WorkbenchViewModel.PixelsPerMil);
        return layers.TranslatePoint(new Point(x, y), _window!)!.Value;
    }

    private static PaintPoint Hole(string name)
    {
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == name);
        return new PaintPoint(hole.XMils, hole.YMils);
    }
}
