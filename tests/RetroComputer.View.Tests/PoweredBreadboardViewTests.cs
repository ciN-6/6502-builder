using Avalonia.Controls.Primitives;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The two grades of the breadboard side by side in the real window, with the core mod and the real logic thread: the standard
/// one with five holes a strip, and the powered one with six and its +5V and GND rails named, each with a chip and an LED plugged
/// in, the workbench powered.
/// </summary>
public sealed class PoweredBreadboardViewTests : IDisposable
{
    private const string CareerId = "powered-breadboard";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private void SaveCareer(DataFolder data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        var career = new JsonObject
        {
            ["schemaVersion"] = 2,
            ["mode"] = "career",
            ["savedAt"] = "2026-12-15T00:00:00+00:00",
            ["money"] = 5000,
            ["inventory"] = new JsonArray(
                new JsonObject { ["part"] = "core.breadboard", ["count"] = 1 },
                new JsonObject { ["part"] = "core.breadboard", ["grade"] = Breadboard.PoweredGradeId, ["count"] = 1 },
                new JsonObject { ["part"] = Hc00.Data.Id, ["count"] = 2 },
                new JsonObject { ["part"] = Led.Data.Id, ["count"] = 2 }),
            ["unlockedTechs"] = new JsonArray("core.hard-wired-nop"),
            ["workbenches"] = new JsonArray("main"),
        };
        File.WriteAllText(data.CareerFile(CareerId), career.ToJsonString());
    }

    [AvaloniaFact]
    public void The_standard_and_the_powered_breadboards_side_by_side_show_five_and_six_holes_a_strip_and_the_named_rails()
    {
        var data = new DataFolder(_folder);
        SaveCareer(data);
        using var logic = new SteppedLogic(data);
        var window = CurrentApp.CreateMainWindow(logic, data);
        window.Width = 1600;
        window.Height = 1000;
        window.Show();

        Click(window, Find<Button>(window, "ContinueButton"));
        Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
        var workbench = career.Workbench;

        workbench.DropPart("core.breadboard", new PaintPoint(3100, 850), grade: PartData.StandardGradeId);
        Until(() => workbench.Layout.Parts.Count == 1);
        var standard = workbench.Layout.Parts.Single();
        workbench.DropPart("core.breadboard", new PaintPoint(3100, 3100), grade: Breadboard.PoweredGradeId);
        Until(() => workbench.Layout.Parts.Count == 2);
        var powered = workbench.Layout.Parts.Single(part => part.Part.Part.Grade == Breadboard.PoweredGradeId);
        Assert.NotEqual(standard.Part.Part.Id, powered.Part.Part.Id);

        PaintPoint Hole(LaidPart board, string name) =>
            workbench.Layout.Holes.Single(hole => hole.HolderId == board.Part.Part.Id && hole.Name == name).At;

        // A chip straddling the groove, its first pin on the row just below it, and an LED across a strip.
        var chip = PackageGeometry.Body(Hc00.Data, PackageGeometry.PinOffsets(Hc00.Data));
        var led = PackageGeometry.Body(Led.Data, PackageGeometry.PinOffsets(Led.Data));
        workbench.DropPart(Hc00.Data.Id, Hole(standard, "f10") + chip.Centre);
        workbench.DropPart(Led.Data.Id, Hole(standard, "a40") + led.Centre);
        workbench.DropPart(Hc00.Data.Id, Hole(powered, "g10") + chip.Centre);
        workbench.DropPart(Led.Data.Id, Hole(powered, "a40") + led.Centre);
        Until(() => workbench.Layout.Parts.Count == 6);

        Click(window, Find<ToggleButton>(window, "PowerSwitch"));
        Settle(0.5);

        Click(window, Find<Button>(window, "ZoomToFitButton"));
        Render();
        Screenshots.Save(window, "issue-290-powered-breadboard.png");

        // The left ends up close: the rail names, the row letters and the hole rows.
        var view = Find<Control>(window, "Viewport").Bounds;
        workbench.ZoomAround(3, 0, 0);
        var (a, b) = (Hole(standard, "e1"), Hole(powered, "f1")); var centre = new PaintPoint((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        var (x, y) = workbench.ToViewport(centre);
        workbench.PanBy(view.Width / 4 - x, view.Height / 2 - y);
        Render();
        Screenshots.Save(window, "issue-290-powered-breadboard-close.png");

        Assert.Equal(5, workbench.Layout.Holes.Count(hole => hole.HolderId == standard.Part.Part.Id && hole.Name.Length == 3 && hole.Name.EndsWith("10", StringComparison.Ordinal) && hole.Name[0] is >= 'a' and <= 'e'));
        Assert.Equal(6, workbench.Layout.Holes.Count(hole => hole.HolderId == powered.Part.Part.Id && hole.Name.Length == 3 && hole.Name.EndsWith("10", StringComparison.Ordinal) && hole.Name[0] is >= 'a' and <= 'f'));
        window.Close();
    }
}
