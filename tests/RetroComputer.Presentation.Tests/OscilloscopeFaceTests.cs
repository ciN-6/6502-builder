using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Instruments;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.Presentation.Tests;

/// <summary>
/// The oscilloscope's face, against the oscilloscope itself on the part test bench: what the face sends is set on the
/// bench, and the face reads the capture the oscilloscope then takes.
/// </summary>
public sealed class OscilloscopeFaceTests : IDisposable
{
    private const int Id = 3;

    /// <summary>The plot the gestures are made on, 100 pixels a division across and 50 up.</summary>
    private const double Width = 1000, Height = 400;

    private sealed class Sent : ILogicChannels
    {
        public List<SetControl> Commands { get; } = [];

        public void Send(Command command) => Commands.Add(Assert.IsType<SetControl>(command));

        public void RequestSnapshot()
        {
        }

        public bool TryTakeEvent(out GameEvent @event)
        {
            @event = null!;
            return false;
        }

        public bool TryTakeSnapshot(out Snapshot snapshot)
        {
            snapshot = null!;
            return false;
        }
    }

    private readonly Localizer _localizer = new();
    private readonly Sent _sent = new();
    private readonly OscilloscopeViewModel _face;
    private readonly PartTestBench _bench = new(1);
    private readonly BenchPart _oscilloscope;
    private readonly BenchNet _ground;
    private int _applied;

    public OscilloscopeFaceTests()
    {
        _localizer.AddModTables(Path.Combine(AppContext.BaseDirectory, "mods", "core"));
        _face = new OscilloscopeViewModel(new ViewChannels(_sent), _localizer);
        _face.Follow(Id, Oscilloscope.Data);

        _oscilloscope = _bench.Place(Oscilloscope.Data, new Oscilloscope(), "100-mhz");
        var (tip, ground) = (_bench.AddNet(), _bench.AddNet());
        _ground = ground;
        _bench.Connect(_oscilloscope, Oscilloscope.Tip1, tip);
        _bench.Connect(_oscilloscope, Oscilloscope.Ground1, ground);
        _bench.Drive(ground, NetValue.Strong0);
        _bench.SetProbe(_oscilloscope, "ch1", 200, new EdgeShape(100, 0, 0));
    }

    public void Dispose() => _face.Dispose();

    /// <summary>What the face sent since the last time, set on the bench.</summary>
    private void Apply()
    {
        for (; _applied < _sent.Commands.Count; _applied++)
            _bench.SetControl(_oscilloscope, _sent.Commands[_applied].ControlId, _sent.Commands[_applied].Value);
    }

    /// <summary>A clock of this period on CH1 for 60 ms, then its reading handed to the face.</summary>
    private void Run(long period)
    {
        // Long enough for several captures, 10 ms at least apart.
        var periods = (int)(60_000_000 / period);
        Apply();
        var shape = new EdgeShape(period > 10_000 ? 100 : 3, 0, 0);
        for (var i = 0; i < periods; i++)
        {
            _bench.Signal(_oscilloscope, "ch1", new SignalEdge(_bench.Now, 0, 5, shape));
            _bench.Advance(period / 2);
            _bench.Signal(_oscilloscope, "ch1", new SignalEdge(_bench.Now, 5, 0, shape));
            _bench.Advance(period - period / 2);
        }

        _face.Read(new OscilloscopeReading(Oscilloscope.Reading, _bench.Reading(_oscilloscope)));
    }

    private (string, int) Last => (_sent.Commands[^1].ControlId, _sent.Commands[^1].Value);

    [Fact]
    public void Its_positions_stand_for_what_the_part_s_do()
    {
        Assert.Equal(Oscilloscope.NanosecondsPerDivision, OscilloscopeScales.NanosecondsPerDivision);
        Assert.Equal(Oscilloscope.VoltsPerDivision, OscilloscopeScales.VoltsPerDivision);
        Assert.Equal((Oscilloscope.Columns, Oscilloscope.DivisionsAcross, Oscilloscope.DivisionsUp),
            (OscilloscopeScales.Columns, OscilloscopeScales.DivisionsAcross, OscilloscopeScales.DivisionsUp));
        Assert.Equal((Oscilloscope.VoltsPerLevelStep, Oscilloscope.DivisionsPerPositionStep),
            (OscilloscopeScales.VoltsPerLevelStep, OscilloscopeScales.DivisionsPerPositionStep));
        int Last(int control) => Oscilloscope.Data.Controls[control].ValueCount - 1;
        Assert.Equal((Last(Oscilloscope.Position1), Last(Oscilloscope.TriggerLevel), Last(Oscilloscope.TriggerPosition)),
            (OscilloscopeScales.LastPosition, OscilloscopeScales.LastLevel, OscilloscopeScales.LastTriggerPosition));
    }

    [Theory]
    [InlineData(1_000, 200)]
    [InlineData(2_000_000, 500_000)]
    public void Auto_frames_a_clock_of_1_MHz_and_one_of_500_Hz(long period, long perDivision)
    {
        // Set far off it, as a player lost might leave it.
        _face.SetTimeBase(0);
        _face.Scale1DownCommand.Execute(null);
        Run(period);

        _face.AutoFrame();
        Run(period);

        Assert.Equal(perDivision, OscilloscopeScales.NanosecondsPerDivision[_face.TimeBase]);
        Assert.Equal(Oscilloscope.Triggered, _face.State);
        // Two periods or more across, whole up and down: 0 and 5 V both on screen, three divisions or more apart.
        var rises = Enumerable.Range(1, OscilloscopeScales.Columns - 1).Count(k => _face.Highs(0)[k] > 2.5 && _face.Highs(0)[k - 1] <= 2.5);
        Assert.InRange(rises, 2, 6);
        var (zero, top) = (_face.ZeroDivisions(0), _face.ZeroDivisions(0) + 5 / _face.VoltsPerDivision(0));
        Assert.InRange(zero, 0.5, 7.5);
        Assert.InRange(top, zero + 2, 7.5);
        Assert.Equal(2.5, _face.LevelVolts, 0.3);
    }

    [Fact]
    public void Auto_with_no_signal_only_sets_Auto()
    {
        _face.ChooseSingleCommand.Execute(null);

        _face.AutoFrame();

        Assert.Equal([("trigger-mode", 2), ("trigger-mode", 0)], _sent.Commands.Select(c => (c.ControlId, c.Value)));
    }

    [Fact]
    public void A_setting_is_sent_only_when_it_changes()
    {
        for (var i = 0; i < 30; i++)
            _face.Wheel(-1);

        Assert.Equal(2, _sent.Commands.Count);
        Assert.Equal(("timebase", 20), Last);
    }

    [Fact]
    public void Dragging_the_trace_the_level_and_the_trigger_point_sets_each()
    {
        _face.SetTimeBase(18);
        Run(2_000_000);

        // CH1 starts 4.5 divisions up with 2 V a division: its high level is 7 up, 50 pixels from the top.
        _face.Press(300, 50, Width, Height);
        _face.Drag(300, 150, Width, Height);
        _face.Release();
        Assert.Equal(("ch1-position", 25), Last);

        // The level, 2.5 V, then 3.75 divisions up: its mark at the right edge, one division higher for 2 V more.
        _face.Press(Width - 2, _face.LevelY(Height), Width, Height);
        _face.Drag(Width - 2, _face.LevelY(Height) - 50, Width, Height);
        _face.Release();
        Assert.Equal(("trigger-level", 90), Last);

        // Where nothing is, sideways: the trigger's point moves with the pointer, a percent for 10 pixels.
        _face.Press(500, 390, Width, Height);
        _face.Drag(700, 390, Width, Height);
        _face.Release();
        Assert.Equal(("trigger-position", 40), Last);
    }

    [Fact]
    public void Two_cursors_give_the_time_and_the_voltage_between_two_points()
    {
        _face.SetTimeBase(18);
        Run(2_000_000);

        _face.NextCursorsCommand.Execute(null);
        var sent = _sent.Commands.Count;
        _face.Press(300, 200, Width, Height);
        _face.Drag(200, 200, Width, Height);
        _face.Release();
        _face.Press(700, 200, Width, Height);
        _face.Drag(400, 200, Width, Height);
        _face.Release();

        // Two divisions of 1 ms apart.
        Assert.Equal("Δt 2.00 ms   1/Δt 500.00 Hz", _face.CursorText!.Text);

        _face.NextCursorsCommand.Execute(null);
        // 2 V a division, 0 V 4.5 up: cursors 7 and 4.5 divisions up are 5 V and 0 V.
        _face.Press(100, Height - 0.6 * Height, Width, Height);
        _face.Drag(100, Height - 7.0 / 8 * Height, Width, Height);
        _face.Release();
        _face.Press(100, Height - 0.2 * Height, Width, Height);
        _face.Drag(100, Height - 4.5 / 8 * Height, Width, Height);
        _face.Release();

        Assert.Equal("CH1   A 5.00 V   B 0.00 V   ΔV 5.00 V", _face.CursorText!.Text);
        // A pointer that lands a hair under 0 V reads 0 V.
        _face.Press(100, Height - 4.5 / 8 * Height, Width, Height);
        _face.Drag(100, Height - 4.5 / 8 * Height + 1e-9, Width, Height);
        _face.Release();
        Assert.Equal("CH1   A 5.00 V   B 0.00 V   ΔV 5.00 V", _face.CursorText!.Text);
        // The cursors are the face's alone.
        Assert.Equal(sent, _sent.Commands.Count);
    }

    [Fact]
    public void The_measures_shown_are_those_of_the_image_held()
    {
        _face.SetTimeBase(18);
        _face.ChooseSingleCommand.Execute(null);
        Run(2_000_000);
        var held = _face.Measures1!.Text;

        // The probe's ground taken off after the capture: the image stays, so do its measures.
        _bench.Drive(_ground, NetValue.Strong1);
        Run(2_000_000);

        Assert.Equal(held, _face.Measures1!.Text);
        Assert.StartsWith("CH1  500.00 Hz", held);
    }

    [Fact]
    public void Its_texts_are_in_both_languages()
    {
        _face.SetTimeBase(18);
        Run(2_000_000);
        _face.ChooseSingleCommand.Execute(null);
        _face.NextCursorsCommand.Execute(null);

        Assert.StartsWith("CH1  500.00 Hz  rise 100.0 ns", _face.Measures1!.Text);
        Assert.Equal("Cursors: time", _face.CursorButtonText.Text);
        _localizer.Language = "fr";
        Assert.StartsWith("CH1  500,00 Hz  montée 100,0 ns", _face.Measures1!.Text);
        Assert.Equal("Curseurs : temps", _face.CursorButtonText.Text);
        Assert.Equal("Source : CH1", _face.SourceText!.Text);
    }
}
