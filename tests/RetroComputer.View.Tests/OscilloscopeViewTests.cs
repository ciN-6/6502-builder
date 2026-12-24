using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using RetroComputer.Game;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Screens;
using RetroComputer.Presentation.Workbenches;
using RetroComputer.Simulation;
using RetroComputer.View.Screens;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The oscilloscope on the workbench of the real window, on the reference build of <em>Assembly</em>: its probes' ends
/// dragged to holes with the pointer, and the live trace of the clock on its screen.
/// </summary>
public sealed class OscilloscopeViewTests : IDisposable
{
    private const string CareerId = "assembly";
    private const int Board = 1, Clock = 4, ResetButton = 6;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "retrocomputer-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public void Probes_dragged_with_the_pointer_to_the_clock_show_its_live_trace()
    {
        var data = new DataFolder(_folder);
        CopyReference(data);
        using var logic = new SteppedLogic(data);
        var window = CurrentApp.CreateMainWindow(logic, data);
        window.Width = 1600;
        window.Height = 1000;
        window.Show();

        Click(window, Find<Button>(window, "ContinueButton"));
        Until(() => window.GetVisualDescendants().OfType<CareerView>().Any(view => view.Opacity == 1));
        var career = Assert.IsType<CareerViewModel>(((ShellViewModel)window.DataContext!).CurrentScreen);
        var workbench = career.Workbench;
        Until(() => workbench.Layout.Part(Clock) is not null);
        career.Drawers.Left.IsOpen = false;
        career.Drawers.Right.IsOpen = false;

        var below = workbench.Layout.Parts.Max(part => part.Bounds.Bottom);
        workbench.DropPart(Oscilloscope.Data.Id, new PaintPoint(3000, below + 1500));
        Until(() => Scope(workbench) is not null);
        var id = Scope(workbench)!.Part.Part.Id;
        workbench.ZoomToFitCommand.Execute(null);
        Render();

        // The clock's column and ground's, then the column of the CPU's A0, which toggles as the program runs.
        DragProbe(window, workbench, id, Oscilloscope.Tip1, Free(workbench, 42));
        DragProbe(window, workbench, id, Oscilloscope.Ground1, Free(workbench, 40));
        DragProbe(window, workbench, id, Oscilloscope.Tip2, Free(workbench, 18));
        DragProbe(window, workbench, id, Oscilloscope.Ground2, Free(workbench, 40));

        var captures = new Captures(id);
        window.FrameLoop.Add(captures);
        var scope = Scope(workbench)!;
        var screen = OscilloscopeDrawing.Screen;
        var corner = OnScreen(window, scope.Origin + new PaintPoint(screen.X, screen.Y));
        var far = OnScreen(window, scope.Origin + new PaintPoint(screen.Right, screen.Bottom));
        var area = new Rect(corner, far);
        Render();
        // The probes' leads come out from behind the case: nothing of a channel's colour is on the screen before power.
        Assert.Equal((0, 0), (Count(window, area, OscilloscopeDrawing.Channel1), Count(window, area, OscilloscopeDrawing.Channel2)));

        Click(window, Find<ToggleButton>(window, "PowerSwitch"));
        // The clock module turned up to 500 Hz, a period every other division, then the reset button pressed so the program runs.
        var knob = workbench.Layout.Part(Clock)!.Origin + ClockModuleDrawing.KnobBounds.Centre;
        while (workbench.Layout.ControlAt(knob)!.Value != 8)
        {
            var value = workbench.Layout.ControlAt(knob)!.Value;
            Assert.True(workbench.PressControl(knob));
            Until(() => workbench.Layout.ControlAt(knob)!.Value == value + 1);
        }

        var button = workbench.Layout.Part(ResetButton)!;
        Assert.True(workbench.PressControl(button.Origin + PushButtonDrawing.ActuatorBounds.Centre));
        var pressed = captures.Count;
        Until(() => captures.Count > pressed + 1);
        workbench.ReleaseControl();
        var released = captures.Count;
        Until(() => captures.Count > released + 20);
        Render();
        // Thin lines, smoothed: a few pixels of the very colour, against none at all before.
        Assert.True(Count(window, area, OscilloscopeDrawing.Channel1) > 20, "CH1's trace");
        Assert.True(Count(window, area, OscilloscopeDrawing.Channel2) > 20, "CH2's trace");

        Screenshots.Save(window, "420-oscilloscope.png");

        // Closer, on the instrument.
        var (x, y) = workbench.ToViewport(scope.Bounds.Centre);
        workbench.ZoomAround(5, x, y);
        workbench.PanBy(0, -140);
        Render();
        Screenshots.Save(window, "420-oscilloscope-zoomed.png");
    }

    /// <summary>A hole nothing is in, of a column's upper half.</summary>
    private static string Free(WorkbenchViewModel workbench, int column) =>
        "fghij".Select(row => $"{row}{column}").First(hole => !workbench.Layout.IsTaken(Board, hole));

    /// <summary>How many captures the oscilloscope's reading counts, as the frames see it.</summary>
    private sealed class Captures(int placedId) : IFrameTarget
    {
        public double Count { get; private set; }

        public void OnSnapshot(Snapshot snapshot)
        {
            foreach (var part in snapshot.Topology.Parts)
            {
                if (part.Part.Id == placedId)
                    Count = snapshot.Readings[part.ReadingOffset + Oscilloscope.Reading.Offset("capture")];
            }
        }

        public void Advance(TimeSpan elapsed)
        {
        }
    }

    private static LaidPart? Scope(WorkbenchViewModel workbench) =>
        workbench.Layout.Parts.SingleOrDefault(part => part.Part.Part.PartId == Oscilloscope.Data.Id);

    private static Point OnScreen(Window window, PaintPoint point)
    {
        var layers = Find<Panel>(window, "Layers");
        var scale = WorkbenchViewModel.PixelsPerMil;
        return layers.TranslatePoint(new Point(point.X * scale, point.Y * scale), window)!.Value;
    }

    /// <summary>Drags the end of a probe from where it rests on the instrument to a hole of the breadboard.</summary>
    private static void DragProbe(Window window, WorkbenchViewModel workbench, int id, int pin, string hole)
    {
        var scope = workbench.Layout.Part(id)!;
        var target = workbench.Layout.PointOf(CircuitPoint.AtHole(Board, hole))!.Value;
        Drag(window, OnScreen(window, scope.Pins[pin - 1]), OnScreen(window, target));
        Until(() => workbench.Layout.Part(id)!.Part.Part.PlantedPins.Any(planted => planted.Pin == pin && planted.Hole == hole));
    }

    private static int Count(Window window, Rect area, PaintColor colour)
    {
        using var frame = window.CaptureRenderedFrame()!;
        var rect = new PixelRect((int)area.X, (int)area.Y, (int)area.Width, (int)area.Height);
        var pixels = new byte[rect.Width * rect.Height * 4];
        var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            frame.CopyPixels(rect, pinned.AddrOfPinnedObject(), pixels.Length, rect.Width * 4);
        }
        finally
        {
            pinned.Free();
        }

        var count = 0;
        for (var i = 0; i < pixels.Length; i += 4)
        {
            // Rendered frames are BGRA or RGBA depending on the platform: either order counts.
            var (a, g, c) = (pixels[i], pixels[i + 1], pixels[i + 2]);
            if (Math.Abs(g - colour.G) < 24
                && ((Math.Abs(c - colour.R) < 24 && Math.Abs(a - colour.B) < 24) || (Math.Abs(a - colour.R) < 24 && Math.Abs(c - colour.B) < 24)))
                count++;
        }

        return count;
    }

    private static void CopyReference(DataFolder data)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", CareerId);
        Directory.CreateDirectory(Path.GetDirectoryName(data.WorkbenchFile(CareerId, "main"))!);
        var career = JsonNode.Parse(File.ReadAllText(Path.Combine(source, "career.json")))!.AsObject();
        career["inventory"]!.AsArray().Add(new JsonObject { ["part"] = Oscilloscope.Data.Id, ["grade"] = "100-mhz", ["count"] = 1 });
        File.WriteAllText(data.CareerFile(CareerId), career.ToJsonString());
        // The clock module at its fastest grade, so the screen has a few periods.
        var bench = File.ReadAllText(Path.Combine(source, "workbenches", "main.json")).Replace("\"slow\"", $"\"{ClockModule.Fast}\"", StringComparison.Ordinal);
        File.WriteAllText(data.WorkbenchFile(CareerId, "main"), bench);
    }
}
