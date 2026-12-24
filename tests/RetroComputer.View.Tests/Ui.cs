using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroComputer.Presentation.Drawers;
using RetroComputer.Presentation.Screens;
using RetroComputer.View.Screens;

namespace RetroComputer.View.Tests;

/// <summary>Finding controls on screen and driving them with the mouse, with no display.</summary>
internal static class Ui
{
    /// <summary>The clock of the tests, set as the game's own; the frames move it.</summary>
    public static HandClock Clock { get; } = new();

    /// <summary>The last window shown, by whichever test: the way in to Avalonia's animation frames, which all windows share.</summary>
    private static TopLevel? _lastShown;

    static Ui() => Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) => _lastShown = window);

    public static App CurrentApp => (App)Application.Current!;

    public static MainWindow OpenMainWindow()
    {
        var window = CurrentApp.CreateMainWindow();
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    public static T Find<T>(Visual root, string name) where T : Control =>
        root.GetVisualDescendants().OfType<T>().SingleOrDefault(control => control.Name == name)
        ?? throw new InvalidOperationException($"No {typeof(T).Name} named {name} on screen.");

    /// <summary>The tab of panel <paramref name="id"/> inside <paramref name="drawer"/>, if it is there.</summary>
    public static Control? Tab(DrawerView drawer, string id) =>
        drawer.GetVisualDescendants().OfType<Control>()
            .FirstOrDefault(control => control.Classes.Contains("tab") && control.DataContext is PanelViewModel panel && panel.Id == id);

    /// <summary>The centre of <paramref name="control"/>, in the window's coordinates.</summary>
    public static Point Centre(Window window, Visual control) =>
        control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;

    public static void Click(Window window, Control control) => Click(window, Centre(window, control));

    public static void Click(Window window, Point at) => BetweenFrames(window, () =>
    {
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
    });

    /// <summary>Presses the left button on <paramref name="from"/>, moves in steps to <paramref name="to"/>, releases.</summary>
    public static void Drag(Window window, Point from, Point to) => BetweenFrames(window, () =>
    {
        window.MouseDown(from, MouseButton.Left);
        for (var step = 1; step <= 10; step++)
        {
            window.MouseMove(from + (to - from) * (step / 10.0), RawInputModifiers.LeftMouseButton);
            Dispatcher.UIThread.RunJobs();
        }

        window.MouseUp(to, MouseButton.Left);
    });

    /// <summary>
    /// Hands the window input with its frame loop stopped, as a player's events arrive between two frames. Avalonia's
    /// headless input helpers tick the render timer twenty times for each event: with the loop running, each tick was a
    /// whole frame drawn again. The logic is not stepped meanwhile, so those frames had nothing new to show: one
    /// frame follows the input instead.
    /// </summary>
    private static void BetweenFrames(Window window, Action input)
    {
        var loop = (window as MainWindow)?.FrameLoop;
        loop?.Stop();
        input();
        Dispatcher.UIThread.RunJobs();
        if (window.IsVisible)
            loop?.Start();
        // The frame that follows the input: what the next steps find drawn and laid out, and the snapshot they are owed.
        Render();
    }

    /// <summary>
    /// Runs the frames and steps the logic until <paramref name="condition"/> holds, a frame at a time. The test's clock is the
    /// frames: <paramref name="seconds"/> is the simulated time the condition has to be reached in, not the time a machine is
    /// given, so it holds on every run, whatever the machine's speed.
    /// </summary>
    public static void Until(Func<bool> condition, double seconds = 5)
    {
        var frames = (int)Math.Ceiling(seconds / SteppedLogic.FrameTime.TotalSeconds);
        for (var frame = 0; !condition(); frame++)
        {
            Assert.True(frame < frames, $"Not reached in {seconds} s of simulated time.");
            Frame();
        }
    }

    /// <summary>Runs frames for <paramref name="seconds"/> of simulated time, for effects that take time to play, such as a fade.</summary>
    public static void Settle(double seconds = 0.4)
    {
        var frames = (int)Math.Ceiling(seconds / SteppedLogic.FrameTime.TotalSeconds);
        for (var frame = 0; frame < frames; frame++)
            Frame();
    }

    /// <summary>Moves on by one frame: the logic by its slices, then what changed laid out and rendered.</summary>
    public static void Frame()
    {
        SteppedLogic.StepAll();
        Tick();
    }

    /// <summary>
    /// Runs one frame without moving the clock: what waits for a frame is called back, then what changed is laid out and
    /// handed to the renderer. The render timer's tick is not enough for that. It completes the previous frame, which brings
    /// on the next only if that one changed something on screen; after a frame that changed nothing, Avalonia waits 16 ms
    /// of the machine's clock instead (<c>MediaContext._animationsTimer</c>). Asking for an animation frame schedules it now.
    /// </summary>
    public static void Tick()
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        _lastShown?.RequestAnimationFrame(_ => { });
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// Buys copies of a part at its lowest grade through the Shop's view model, as the Shop panel's button does, once the
    /// Shop sells it, and waits for them to reach the Inventory.
    /// </summary>
    public static void Buy(CareerViewModel career, string partId, int quantity = 1)
    {
        Until(() => career.Shop.Items.Any(item => item.PartId == partId && !item.IsEquipmentGrade));
        var held = () => career.Workbench.Inventory.Items.Where(item => item.PartId == partId).Sum(item => item.Count);
        var before = held();
        var line = career.Shop.Items.First(item => item.PartId == partId && !item.IsEquipmentGrade);
        line.Quantity = quantity;
        career.Shop.BuyCommand.Execute(line);
        Until(() => held() >= before + quantity);
    }

    /// <summary>What the explanation of A hard-wired NOP has the player place first, bought: the breadboard, the module, the CPU and wires.</summary>
    public static void BuyMainBuild(CareerViewModel career, int wires = 60)
    {
        Buy(career, "core.breadboard");
        Buy(career, "core.power-module");
        Buy(career, "core.w65c02s");
        Buy(career, "core.wire", wires);
    }

    /// <summary>The colour of one pixel of a captured frame, whichever order the frame holds its bytes in.</summary>
    public static Color ColourAt(Bitmap frame, int x, int y)
    {
        var pixel = new byte[4];
        var pinned = GCHandle.Alloc(pixel, GCHandleType.Pinned);
        try
        {
            frame.CopyPixels(new PixelRect(x, y, 1, 1), pinned.AddrOfPinnedObject(), 4, 4);
        }
        finally
        {
            pinned.Free();
        }

        var bgra = frame.Format == PixelFormat.Bgra8888;
        return Color.FromArgb(pixel[3], pixel[bgra ? 2 : 0], pixel[1], pixel[bgra ? 0 : 2]);
    }

    /// <summary>Lays out and renders what changed.</summary>
    public static void Render()
    {
        Dispatcher.UIThread.RunJobs();
        Tick();
    }
}
