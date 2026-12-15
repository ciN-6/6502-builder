using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The 28C256 of <em>A ROM full of instructions</em> in the real window, with the core mod and the real logic thread: a
/// saved career that has just unlocked the tech, with a breadboard on its workbench and the EEPROM in its inventory.
/// </summary>
public sealed class RomViewTests : IDisposable
{
    private const string Rom = "core.at28c256", CareerId = "rom";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void The_EEPROM_dropped_across_the_groove_straddles_it_and_shows_its_silkscreen_and_the_tech_opens_the_Editor()
    {
        var data = new DataFolder(_folder);
        SaveCareer(data);
        using var logic = CurrentApp.StartLogicThread(data);
        var window = CurrentApp.CreateMainWindow(logic, data);
        window.Width = 1600;
        window.Height = 1000;
        window.Show();

        Click(window, Find<Button>(window, "ContinueButton"));
        Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
        var workbench = career.Workbench;
        Until(() => workbench.Layout.Parts.Count == 1 && workbench.Inventory.Items.Any(item => item.PartId == Rom));
        Assert.Equal("28C256 EEPROM, 32 KiB", workbench.Inventory.Items.Single(item => item.PartId == Rom).Name.Text);

        // The tech opens the Editor in the right drawer.
        Until(() => career.Drawers.Right.Tabs.Any(tab => tab.Id == CorePanels.Editor));

        // Dropped by its body, pin 1 on f10: it straddles the groove, pins 1–14 along row f and 15–28 back along row b, 600 mils apart.
        var body = PackageGeometry.Body(At28C256.Data, PackageGeometry.PinOffsets(At28C256.Data));
        workbench.DropPart(Rom, Hole("f10") + body.Centre);
        Until(() => workbench.Layout.Parts.Any(part => part.Part.Part.PartId == Rom));
        var rom = workbench.Layout.Parts.Single(part => part.Part.Part.PartId == Rom);
        Assert.Equal(
            [.. Enumerable.Range(10, 14).Select(column => Hole($"f{column}")), .. Enumerable.Range(10, 14).Reverse().Select(column => Hole($"b{column}"))],
            rom.Pins);
        Assert.DoesNotContain(workbench.Inventory.Items, item => item.PartId == Rom);

        // For the author's screenshot: the EEPROM up close, its silkscreen untranslated.
        Click(window, Find<Button>(window, "ZoomToFitButton"));
        var (x, y) = workbench.ToViewport(Hole("d16"));
        workbench.ZoomAround(4, x, y);
        (x, y) = workbench.ToViewport(Hole("d16"));
        workbench.PanBy(450 - x, 330 - y);
        Until(() => !career.Announcement.IsShown && !career.Refusal.IsShown, seconds: 10);
        Render();
        Screenshots.Save(window, "rom-full-of-instructions.png");
        window.Close();
    }

    /// <summary>A career that has just unlocked <em>A ROM full of instructions</em>: a breadboard placed, the EEPROM in hand.</summary>
    private static void SaveCareer(DataFolder data)
    {
        var careerFile = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["mode"] = "career",
            ["savedAt"] = "2026-12-15T00:00:00+00:00",
            ["money"] = 13000,
            ["inventory"] = new JsonObject { [Rom] = 1, ["core.wire"] = 80 },
            ["unlockedTechs"] = new JsonArray("core.bus-monitor", "core.clock", "core.reset", "core.rom-full-of-instructions", "core.the-bare-processor"),
            ["equipmentGrades"] = new JsonObject { ["core.clock-module"] = "slow" },
            ["partsPlaced"] = new JsonObject(),
            ["workbenches"] = new JsonArray("main"),
        };
        var workbench = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["parts"] = new JsonArray(new JsonObject
            {
                ["id"] = 1, ["part"] = "core.breadboard", ["shape"] = ShapeFingerprint.Of(Breadboard.Data), ["x"] = 0, ["y"] = 0,
            }),
            ["wires"] = new JsonArray(),
            ["controls"] = new JsonArray(),
        };
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        File.WriteAllText(data.CareerFile(CareerId), careerFile.ToJsonString());
        File.WriteAllText(data.WorkbenchFile(CareerId, "main"), workbench.ToJsonString());
    }

    private static PaintPoint Hole(string name)
    {
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == name);
        return new PaintPoint(hole.XMils, hole.YMils);
    }
}
