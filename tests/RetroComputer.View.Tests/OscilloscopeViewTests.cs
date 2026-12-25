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
using RetroComputer.Presentation.Drawers;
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

    private sealed record Session(SteppedLogic Logic, MainWindow Window, CareerViewModel Career, WorkbenchViewModel Workbench, int Id) : IDisposable
    {
        public void Dispose()
        {
            Window.Close();
            Logic.Dispose();
        }
    }

    /// <summary>The reference build loaded in the real window, an oscilloscope dropped on it and its probes dragged to holes.</summary>
    private Session Open()
    {
        var data = new DataFolder(_folder);
        CopyReference(data);
        var logic = new SteppedLogic(data);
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
        Until(() => LaidOscilloscope(workbench) is not null);
        var id = LaidOscilloscope(workbench)!.Part.Part.Id;
        workbench.ZoomToFitCommand.Execute(null);
        Render();

        // The clock's column and ground's, then the column of the CPU's A0, which toggles as the program runs.
        DragProbe(window, workbench, id, Oscilloscope.Tip1, Free(workbench, 42));
        DragProbe(window, workbench, id, Oscilloscope.Ground1, Free(workbench, 40));
        DragProbe(window, workbench, id, Oscilloscope.Tip2, Free(workbench, 18));
        DragProbe(window, workbench, id, Oscilloscope.Ground2, Free(workbench, 40));
        return new Session(logic, window, career, workbench, id);
    }

    /// <summary>Switches on, turns the clock module up to 500 Hz and lets the program run for twenty captures.</summary>
    private static Captures Run(Session session)
    {
        var (_, window, _, workbench, id) = session;
        var captures = new Captures(id);
        window.FrameLoop.Add(captures);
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
        return captures;
    }

    [AvaloniaFact]
    public void Probes_dragged_with_the_pointer_to_the_clock_show_its_live_trace()
    {
        using var session = Open();
        var (_, window, _, workbench, _) = session;
        var oscilloscope = LaidOscilloscope(workbench)!;
        var screen = OscilloscopeDrawing.Screen;
        var corner = OnScreen(window, oscilloscope.Origin + new PaintPoint(screen.X, screen.Y));
        var far = OnScreen(window, oscilloscope.Origin + new PaintPoint(screen.Right, screen.Bottom));
        var area = new Rect(corner, far);
        Render();
        // The probes' leads come out from behind the case: nothing of a channel's colour is on the screen before power.
        Assert.Equal((0, 0), (Count(window, area, OscilloscopeDrawing.Channel1), Count(window, area, OscilloscopeDrawing.Channel2)));

        Run(session);
        Render();
        // Thin lines, smoothed: a few pixels of the very colour, against none at all before.
        Assert.True(Count(window, area, OscilloscopeDrawing.Channel1) > 20, "CH1's trace");
        Assert.True(Count(window, area, OscilloscopeDrawing.Channel2) > 20, "CH2's trace");

        Screenshots.Save(window, "420-oscilloscope.png");

        // Closer, on the instrument.
        var (x, y) = workbench.ToViewport(oscilloscope.Bounds.Centre);
        workbench.ZoomAround(5, x, y);
        workbench.PanBy(0, -140);
        Render();
        Screenshots.Save(window, "420-oscilloscope-zoomed.png");
    }

    private static void OpenFace(Session session)
    {
        var (_, window, career, _, _) = session;
        var drawer = Find<DrawerView>(window, "BottomDrawer");
        Click(window, Tab(drawer, CorePanels.OscilloscopeFace)!);
        Until(() => career.Drawers.Bottom.IsOpen && window.GetVisualDescendants().OfType<OscilloscopeView>().Any());
        career.Drawers.Bottom.Resize(560);
        Settle();
        Render();
    }

    /// <summary>A setting as the small front on the workbench has it, which is what it draws from.</summary>
    private static int Setting(Session session, string control) =>
        LaidOscilloscope(session.Workbench)!.Part.ControlValues[Oscilloscope.Data.ControlIndex(control)];

    private static OscilloscopeView Face(Session session) => session.Window.GetVisualDescendants().OfType<OscilloscopeView>().Single();

    /// <summary>A button of the face clicked, then the setting waited for on the workbench.</summary>
    private static void Press(Session session, string button, string control, int value)
    {
        Click(session.Window, Find<Button>(Face(session), button));
        Until(() => Setting(session, control) == value);
    }

    /// <summary>A point of the face's plot: columns from its left, divisions from its bottom.</summary>
    private static Point At(Session session, double column, double divisionsUp)
    {
        var screen = Find<OscilloscopeScreen>(Face(session), "Screen");
        var plot = screen.Plot;
        return screen.TranslatePoint(
            new Point(plot.X + column / Oscilloscope.Columns * plot.Width, plot.Bottom - divisionsUp / Oscilloscope.DivisionsUp * plot.Height),
            session.Window)!.Value;
    }

    [AvaloniaFact]
    public void Each_setting_is_made_on_the_face_and_shows_on_the_small_front()
    {
        using var session = Open();
        Run(session);
        OpenFace(session);
        var window = session.Window;

        Press(session, "TimeBaseUp", "timebase", 19);
        Press(session, "TimeBaseDown", "timebase", 18);
        Press(session, "Scale1Up", "ch1-scale", 3);
        Press(session, "Scale1Down", "ch1-scale", 2);
        Press(session, "Scale2Down", "ch2-scale", 1);
        Press(session, "Scale2Up", "ch2-scale", 2);
        Press(session, "Shown1", "ch1-shown", 0);
        Press(session, "Shown1", "ch1-shown", 1);
        Press(session, "Shown2", "ch2-shown", 0);
        Press(session, "Shown2", "ch2-shown", 1);
        Press(session, "SourceButton", "trigger-source", 1);
        Press(session, "SourceButton", "trigger-source", 0);
        Press(session, "EdgeButton", "trigger-edge", 1);
        Press(session, "EdgeButton", "trigger-edge", 0);
        Press(session, "ModeNormal", "trigger-mode", Oscilloscope.Normal);
        Press(session, "ModeSingle", "trigger-mode", Oscilloscope.Single);
        Press(session, "ModeAuto", "trigger-mode", Oscilloscope.Auto);
        Settle();

        // The wheel over the screen: the time base.
        window.MouseWheel(At(session, 250, 4), new Vector(0, 1));
        Until(() => Setting(session, "timebase") == 17);
        window.MouseWheel(At(session, 250, 4), new Vector(0, -1));
        Until(() => Setting(session, "timebase") == 18);
        Settle();

        // CH1's high level, 7 divisions up, taken and dragged one down.
        Drag(window, At(session, 125, 7), At(session, 125, 6));
        Until(() => Setting(session, "ch1-position") == 35);
        // The level, 2.5 V and so 4.75 divisions up now, by its mark at the right edge, up half a division.
        Drag(window, At(session, 503, 4.75), At(session, 503, 5.25));
        Until(() => Setting(session, "trigger-level") == 70);
        // The trigger's point, by its mark along the top, to the middle.
        Drag(window, At(session, 100, 7.9), At(session, 250, 7.9));
        Until(() => Setting(session, "trigger-position") == 50);
        // CH2's low level, a division up.
        Drag(window, At(session, 250, 1), At(session, 250, 2));
        Until(() => Setting(session, "ch2-position") != 10);
    }

    [AvaloniaFact]
    public void Auto_frames_the_clock_and_Single_captures_once_then_keeps_its_image()
    {
        using var session = Open();
        var captures = Run(session);
        OpenFace(session);
        Press(session, "TimeBaseUp", "timebase", 19);
        Press(session, "Scale1Up", "ch1-scale", 3);
        Settle();

        Press(session, "AutoButton", "timebase", 17);
        Until(() => Setting(session, "ch1-scale") == 2);

        Press(session, "ModeSingle", "trigger-mode", Oscilloscope.Single);
        var face = session.Career.Oscilloscope;
        Until(() => face.State == Oscilloscope.Held);
        var (count, image) = (captures.Count, face.Highs(0).ToArray());
        Settle(1);
        Assert.Equal(count, captures.Count);
        Assert.Equal(image, face.Highs(0).ToArray());

        // Armed again: one more, then held.
        Click(session.Window, Find<Button>(Face(session), "ArmButton"));
        Until(() => captures.Count == count + 1);
        Settle(1);
        Assert.Equal(count + 1, captures.Count);
    }

    [AvaloniaFact]
    public void The_face_with_its_cursors_reads_in_both_languages()
    {
        using var session = Open();
        Run(session);
        OpenFace(session);
        var window = session.Window;
        var face = Face(session);
        Press(session, "AutoButton", "timebase", 17);
        Settle();

        Click(window, Find<Button>(face, "CursorButton"));
        Render();
        // A period of the clock: its rising edges are 2 ms, 200 columns, apart.
        Drag(window, At(session, 150, 1), At(session, 100, 1));
        Drag(window, At(session, 350, 1), At(session, 500 * 0.6, 1));
        Settle();
        var readout = Find<TextBlock>(face, "CursorReadout");
        Assert.StartsWith("Δt 2.00 ms", readout.Text);
        Assert.StartsWith("CH1  500.00 Hz", Find<TextBlock>(face, "Measures1").Text);
        Screenshots.Save(window, "421-oscilloscope-time-en.png");

        CurrentApp.Localizer.Language = "fr";
        Settle();
        Assert.StartsWith("Δt 2,00 ms", readout.Text);
        Assert.StartsWith("CH1  500,00 Hz  montée", Find<TextBlock>(face, "Measures1").Text);
        Screenshots.Save(window, "421-oscilloscope-time-fr.png");

        Click(window, Find<Button>(face, "CursorButton"));
        Render();
        // The clock's two levels: with 0 V 4.8 divisions up and 2 V a division, after Auto, 7.3 and 4.8 up.
        var zero = session.Career.Oscilloscope.ZeroDivisions(0);
        Drag(window, At(session, 200, 4.8), At(session, 200, zero + 2.5));
        Drag(window, At(session, 200, 1.6), At(session, 200, zero));
        Settle();
        Assert.Contains("ΔV 5,", readout.Text);
        Screenshots.Save(window, "421-oscilloscope-voltage-fr.png");
        CurrentApp.Localizer.Language = "en";
        Settle();
        Screenshots.Save(window, "421-oscilloscope-voltage-en.png");
    }

    [AvaloniaFact]
    public void At_the_drawer_s_usual_height_the_screen_and_the_settings_under_it_are_both_there_to_use()
    {
        using var session = Open();
        var (_, window, career, _, _) = session;
        Click(window, Tab(Find<DrawerView>(window, "BottomDrawer"), CorePanels.OscilloscopeFace)!);
        Until(() => career.Drawers.Bottom.IsOpen && window.GetVisualDescendants().OfType<OscilloscopeView>().Any());
        Settle();
        Render();

        var face = Face(session);
        var screen = Find<OscilloscopeScreen>(face, "Screen");
        var button = Find<Button>(face, "TimeBaseUp");
        Assert.True(screen.Bounds.Height >= 100);
        // The button is what a click there reaches: nothing is painted over it, and it is not scrolled away.
        var hit = window.InputHitTest(Centre(window, button)) as Visual;
        Assert.True(hit is not null && (ReferenceEquals(hit, button) || button.IsVisualAncestorOf(hit)), $"{hit} is over the button");
        Press(session, "TimeBaseUp", "timebase", 19);
        Screenshots.Save(window, "421-oscilloscope-low-drawer.png");
    }

    [AvaloniaFact]
    public void The_control_panel_lists_only_what_the_small_front_has()
    {
        using var session = Open();
        Until(() => session.Career.ControlPanel.Sections.Any(section => section.PlacedId == session.Id));

        var controls = session.Career.ControlPanel.Sections.Single(section => section.PlacedId == session.Id).Controls;

        Assert.Equal(
            ["timebase", "ch1-scale", "ch2-scale", "trigger-source", "trigger-edge", "trigger-mode", "trigger-level", "arm"],
            controls.Select(control => control.Id));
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

    private static LaidPart? LaidOscilloscope(WorkbenchViewModel workbench) =>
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
        var oscilloscope = workbench.Layout.Part(id)!;
        var target = workbench.Layout.PointOf(CircuitPoint.AtHole(Board, hole))!.Value;
        Drag(window, OnScreen(window, oscilloscope.Pins[pin - 1]), OnScreen(window, target));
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
