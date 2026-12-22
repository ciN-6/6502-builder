using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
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
/// The potentiometer's knob dragged with the mouse in the real window, with the core mod and the real logic thread: the
/// part is in the Inventory of a saved career, with no need to unlock the tech that sells it.
/// </summary>
public sealed class PotentiometerViewTests : IDisposable
{
    private const string CareerId = "pot";
    private const int Board = 1, Pot = 2;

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
                new JsonObject { ["part"] = Potentiometer.Data.Id, ["count"] = 1 }),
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
    public void Dragging_the_knob_with_the_mouse_turns_it_up_or_to_the_right_clockwise_without_moving_the_part_and_the_wheel_keeps_the_zoom()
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

        workbench.DropPart("core.breadboard", new PaintPoint(3100, 850));
        Until(() => workbench.Layout.Part(Board) is not null);
        var body = PackageGeometry.Body(Potentiometer.Data, PackageGeometry.PinOffsets(Potentiometer.Data));
        workbench.DropPart(Potentiometer.Data.Id, Hole("h20") + body.Centre);
        Until(() => workbench.Layout.Part(Pot) is not null);
        var pot = workbench.Layout.Part(Pot)!;
        Assert.Equal(Hole("h20"), pot.Pins[0]);
        Assert.Equal([Potentiometer.InitialAngle], pot.Part.ControlValues);

        // Close in on the pot, the point under the pointer staying put.
        var knobAt = pot.Origin + Potentiometer.KnobBounds.Centre;
        var (viewX, viewY) = workbench.ToViewport(knobAt);
        workbench.ZoomAround(7, viewX, viewY);
        var zoom = workbench.Zoom;
        Assert.True(zoom > 3);
        Render();
        Screenshots.Save(window, "issue-279-pot-halfway.png");

        int Angle() => workbench.Layout.Part(Pot)!.Part.ControlValues[Potentiometer.Angle];
        Point Knob() => ScreenPoint(window, workbench.Layout.Part(Pot)!.Origin + Potentiometer.KnobBounds.Centre);

        // Up and to the right: clockwise, so a larger angle. The mouse moves 40 pixels up and 20 to the right.
        var start = Knob();
        window.MouseDown(start, MouseButton.Left);
        for (var step = 1; step <= 10; step++)
        {
            window.MouseMove(start + new Vector(2 * step, -4 * step), RawInputModifiers.LeftMouseButton);
            Dispatcher.UIThread.RunJobs();
        }
        Until(() => Angle() == Potentiometer.InitialAngle + 60);
        Render();
        Screenshots.Save(window, "issue-279-pot-clockwise.png");
        window.MouseUp(start + new Vector(20, -40), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        // The part stayed where it was and nothing was selected or moved by the gesture.
        Assert.Equal(pot.Pins, workbench.Layout.Part(Pot)!.Pins);
        Assert.False(workbench.IsMoving);

        // Down and to the left, with a fine drag (Shift): a quarter as fast.
        start = Knob();
        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(start + new Vector(-40, 40), RawInputModifiers.LeftMouseButton | RawInputModifiers.Shift);
        Dispatcher.UIThread.RunJobs();
        window.MouseUp(start + new Vector(-40, 40), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Until(() => Angle() == Potentiometer.InitialAngle + 60 - 20);
        Render();
        Screenshots.Save(window, "issue-279-pot-counterclockwise.png");

        // The wheel over the knob zooms, as everywhere else, and turns nothing.
        var before = Angle();
        window.MouseWheel(Knob(), new Vector(0, -1));
        Dispatcher.UIThread.RunJobs();
        Assert.True(workbench.Zoom < zoom);
        Assert.Equal(before, Angle());
        window.Close();
    }

    private static Point ScreenPoint(Window window, PaintPoint point)
    {
        var layers = Find<Panel>(window, "Layers");
        var scale = WorkbenchViewModel.PixelsPerMil;
        return layers.TranslatePoint(new Point(point.X * scale, point.Y * scale), window)!.Value;
    }
}
