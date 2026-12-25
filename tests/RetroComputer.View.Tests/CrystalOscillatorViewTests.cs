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

/// <summary>The crystal oscillator dropped on a breadboard in the real window, with the core mod.</summary>
public sealed class CrystalOscillatorViewTests : IDisposable
{
    private const string CareerId = "can";
    private const int Board = 1, Can = 2;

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
                new JsonObject { ["part"] = CrystalOscillator.Data.Id, ["count"] = 1 }),
            ["unlockedTechs"] = new JsonArray("core.hard-wired-nop"),
            ["workbenches"] = new JsonArray("main"),
        };
        File.WriteAllText(data.CareerFile(CareerId), career.ToJsonString());
    }

    private static PaintPoint Hole(string name)
    {
        var hole = Breadboard.Data.Holes.Single(hole => hole.Name == name);
        return new PaintPoint(hole.XMils, hole.YMils);
    }

    [AvaloniaFact]
    public void Dropped_across_the_groove_it_takes_four_holes_and_shows_as_a_metal_can()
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

        workbench.DropPart("core.breadboard", new PaintPoint(3100, 850));
        Until(() => workbench.Layout.Part(Board) is not null);
        var body = PackageGeometry.Body(CrystalOscillator.Data, PackageGeometry.PinOffsets(CrystalOscillator.Data));
        workbench.DropPart(CrystalOscillator.Data.Id, Hole("f20") + body.Centre);
        Until(() => workbench.Layout.Part(Can) is not null);
        var can = workbench.Layout.Part(Can)!;
        Assert.Equal(Hole("f20"), can.Pins[0]);
        Assert.Equal(4, can.Part.Part.PlantedPins.Count);

        var (viewX, viewY) = workbench.ToViewport(Hole("f23") + new PaintPoint(0, -150));
        workbench.ZoomAround(6, viewX, viewY);
        Render();
        Screenshots.Save(window, "issue-422-oscillator.png");
    }
}
