// PROTOTYPE, jetable. La vraie vue, sans fenêtre : clics, simulation sur son thread, rendu Skia capturé en PNG.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using AvaloniaVue;
using Xunit;
using Proto.Core;

[assembly: AvaloniaTestApplication(typeof(TestApp))]

public sealed class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

public class HeadlessTests
{
    static (Window, MainView) Open()
    {
        var view = new MainView(threaded: true);
        var window = new Window { Width = 1320, Height = 760, Content = view };
        window.Show();
        return (window, view);
    }

    /// Fait tourner le dispatcher et l'horloge de rendu jusqu'à ce que la condition tienne (la simulation vit sur son propre thread).
    static void Until(Func<bool> condition, double seconds = 5)
    {
        var end = DateTime.UtcNow.AddSeconds(seconds);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "timed out");
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(5);
        }
    }

    [AvaloniaFact]
    public void Clicking_two_holes_with_the_wire_tool_adds_a_wire_through_a_command()
    {
        var (window, view) = Open();
        Until(() => view.LastSnapshot?.Topology.Parts.Length == 6);
        int wires = view.LastSnapshot!.Topology.Wires.Length;

        // Un vrai clic souris sur le trou j20, à travers la transformation de zoom, puis un second par l'API.
        var hole = new Hole(19, Board.RowJ);
        var screen = view.World.TranslatePoint(Geo.Pos(hole), window)!.Value;
        window.MouseDown(screen, MouseButton.Left);
        window.MouseUp(screen, MouseButton.Left);
        view.ClickHole(new Hole(19, Board.BottomPlus));

        Until(() => view.LastSnapshot!.Topology.Wires.Length == wires + 1);
        var wire = view.LastSnapshot!.Topology.Wires[^1];
        Assert.Equal(hole, wire.A);
        Assert.Equal(new Hole(19, Board.BottomPlus), wire.B);
    }

    [AvaloniaFact]
    public void A_short_makes_the_chips_smoke_and_writes_to_the_console()
    {
        var (window, view) = Open();
        Until(() => view.LastSnapshot?.Topology.Parts.Length == 6);
        view.Send(new AddWire("short", new Hole(28, Board.TopPlus), new Hole(28, Board.TopMinus)));
        Until(() => view.Smoke.Count > 50);
        Assert.Equal(2, view.State.HotParts.Count);
        Assert.Contains(view.ConsoleLines, l => l.Contains("Short circuit"));

        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
#pragma warning disable CS0618
        frame!.Save(Path.Combine(AppContext.BaseDirectory, "headless-short.png"));
#pragma warning restore CS0618
    }

    [AvaloniaFact]
    public void An_unknown_mnemonic_selects_it_in_the_editor()
    {
        var (_, view) = Open();
        view.Editor.Text = "reset:\n  lda #1\n  ldq #2\n";
        view.Assemble();
        Assert.Equal("ldq", view.Editor.SelectedText);
        Assert.Contains("Line 3 column 3", view.ConsoleLines[^1]);
    }

    [AvaloniaFact]
    public void Switching_language_retranslates_static_and_formatted_texts()
    {
        var (_, view) = Open();
        Until(() => view.LastSnapshot is not null);
        var step = view.StepButton;
        Assert.Equal("Step 1 cycle", step.Content);
        Tr.I.Language = "fr";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Avancer d'un cycle", step.Content);
        Assert.Equal("Alimentation : MARCHE", view.PowerButton.Content);
        Tr.I.Language = "en";
    }
}
