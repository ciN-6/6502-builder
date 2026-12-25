using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Instruments;
using RetroComputer.Presentation.Localization;
using Scales = RetroComputer.Presentation.Instruments.OscilloscopeScales;

namespace RetroComputer.Presentation.Panels;

/// <summary>Which cursors the screen shows: none, two instants or two voltages.</summary>
public enum CursorKind
{
    Off,
    Time,
    Voltage,
}

/// <summary>
/// The oscilloscope's face: its screen as the view draws it, and everything that sets it. It follows the first oscilloscope
/// placed. Every setting is one of the part's controls, sent with <see cref="SetControl"/> only when its value changes, so
/// the small front on the workbench shows the same. The two cursors are the view's alone and are not saved. Gestures on the
/// screen come in pixels of the plot, from its top left corner, with the plot's size.
/// </summary>
public sealed partial class OscilloscopeViewModel : ObservableObject, IDisposable
{
    public const string TimeBaseId = "timebase", SourceId = "trigger-source", EdgeId = "trigger-edge", ModeId = "trigger-mode",
        LevelId = "trigger-level", TriggerPositionId = "trigger-position", ArmId = "arm";

    public const int AutoMode = 0, NormalMode = 1, SingleMode = 2;

    /// <summary>How near the pointer takes a cursor, a marker or a trace, in pixels.</summary>
    private const double Reach = 8;

    /// <summary>The channels as the instrument's front writes them, in any language.</summary>
    private static readonly string[] ChannelNames = ["CH1", "CH2"];

    private readonly ViewChannels _channels;
    private readonly Localizer _localizer;
    private readonly Dictionary<string, int> _values = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _sent = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (Message Message, MessageText Text)> _texts = new(StringComparer.Ordinal);
    private readonly double[][] _lows = [new double[Scales.Columns], new double[Scales.Columns]];
    private readonly double[][] _highs = [new double[Scales.Columns], new double[Scales.Columns]];
    private readonly double[] _frequency = new double[2], _rise = new double[2], _highest = new double[2], _lowest = new double[2],
        _period = new double[2], _dip = new double[2];
    /// <summary>Whether each probe is grounded now, which Auto goes by, and whether it was when the image shown was taken.</summary>
    private readonly bool[] _grounded = new bool[2], _capturedGrounded = new bool[2];
    private readonly double[] _timeCursors = [0.3, 0.7], _voltageCursors = [0.6, 0.2];

    private PartData? _data;
    private int _placedId;
    private double _columnNanoseconds;
    private Gesture? _gesture;

    public OscilloscopeViewModel(ViewChannels channels, Localizer localizer)
    {
        _channels = channels;
        _localizer = localizer;
    }

    /// <summary>Something the screen or the buttons show changed.</summary>
    public event EventHandler? Changed;

    /// <summary>The placed oscilloscope the face follows, if one is.</summary>
    public int? PlacedId => _data is null ? null : _placedId;

    public int TimeBase => Get(TimeBaseId);

    public int Source => Get(SourceId);

    public int Edge => Get(EdgeId);

    public int Mode => Get(ModeId);

    public int Level => Get(LevelId);

    public int TriggerPosition => Get(TriggerPositionId);

    public int Scale(int channel) => Get(Of(channel, "scale"));

    public int Position(int channel) => Get(Of(channel, "position"));

    public bool IsShown(int channel) => Get(Of(channel, "shown")) != 0;

    public bool IsShown1 => IsShown(0);

    public bool IsShown2 => IsShown(1);

    public bool IsAutoMode => Mode == AutoMode;

    public bool IsNormalMode => Mode == NormalMode;

    public bool IsSingleMode => Mode == SingleMode;

    /// <summary>Whether it holds a capture to draw: none while the workbench is off or before the first.</summary>
    public bool HasCapture { get; private set; }

    public int State { get; private set; }

    public int TriggerColumn { get; private set; } = -1;

    public ReadOnlySpan<double> Lows(int channel) => _lows[channel];

    public ReadOnlySpan<double> Highs(int channel) => _highs[channel];

    public double VoltsPerDivision(int channel) => Scales.VoltsPerDivision[Scale(channel)];

    /// <summary>How many divisions above the bottom of the screen a channel's 0 V is.</summary>
    public double ZeroDivisions(int channel) => Position(channel) * Scales.DivisionsPerPositionStep;

    public double LevelVolts => Level * Scales.VoltsPerLevelStep;

    public CursorKind Cursors { get; private set; }

    /// <summary>Where the two cursors are: instants as a share of the width from the left, voltages of the height from the bottom.</summary>
    public IReadOnlyList<double> CursorPlaces => Cursors == CursorKind.Voltage ? _voltageCursors : _timeCursors;

    public MessageText? TimeBaseText => PositionName(TimeBaseId);

    public MessageText? Scale1Text => PositionName(Of(0, "scale"));

    public MessageText? Scale2Text => PositionName(Of(1, "scale"));

    public MessageText? SourceText => Text("source", _data is null ? null : new Message("core.ui.oscilloscope.source",
        MessageArgument.Key("channel", PositionKey(SourceId))));

    public MessageText? EdgeText => PositionName(EdgeId);

    public MessageText? LevelText => Text("level", _data is null ? null : new Message("core.ui.oscilloscope.level",
        MessageArgument.Quantity("level", LevelVolts, new Unit("V"))));

    public MessageText CursorButtonText => Text("cursor-button", new Message(Cursors switch
    {
        CursorKind.Time => "core.ui.oscilloscope.cursors.time",
        CursorKind.Voltage => "core.ui.oscilloscope.cursors.voltage",
        _ => "core.ui.oscilloscope.cursors.off",
    }))!;

    public MessageText StateText => Text("state", new Message((HasCapture ? State : 0) switch
    {
        1 => "core.ui.face.oscilloscope.state.triggered",
        2 => "core.ui.face.oscilloscope.state.auto",
        3 => "core.ui.face.oscilloscope.state.held",
        _ => "core.ui.face.oscilloscope.state.waiting",
    }))!;

    public MessageText? Measures1 => Measures(0);

    public MessageText? Measures2 => Measures(1);

    /// <summary>What the two cursors measure; nothing with none shown.</summary>
    public MessageText? CursorText => Text("cursors", _data is null ? null : Cursors switch
    {
        CursorKind.Time => TimeMeasured(),
        CursorKind.Voltage => VoltageMeasured(),
        _ => null,
    });

    private Message TimeMeasured()
    {
        var seconds = Math.Abs(_timeCursors[1] - _timeCursors[0]) * Scales.Columns * ColumnNanoseconds * 1e-9;
        return new Message("core.ui.oscilloscope.delta-time",
            MessageArgument.Quantity("time", seconds, new Unit("s")),
            MessageArgument.Quantity("frequency", seconds > 0 ? 1 / seconds : 0, new Unit("Hz")));
    }

    private Message VoltageMeasured()
    {
        // To the millivolt: a cursor on 0 V reads 0, not the last bit of a sum; adding 0 keeps it from reading −0.
        double Volts(double place) => Math.Round((place * Scales.DivisionsUp - ZeroDivisions(Source)) * VoltsPerDivision(Source), 3) + 0.0;
        var (a, b) = (Volts(_voltageCursors[0]), Volts(_voltageCursors[1]));
        return new Message("core.ui.oscilloscope.delta-volts",
            MessageArgument.Raw("channel", ChannelNames[Source]),
            MessageArgument.Quantity("a", a, new Unit("V")),
            MessageArgument.Quantity("b", b, new Unit("V")),
            MessageArgument.Quantity("delta", Math.Abs(a - b), new Unit("V")));
    }

    /// <summary>The time a column of the image stands for: the capture's, or with none the time base's.</summary>
    private double ColumnNanoseconds => HasCapture && _columnNanoseconds > 0
        ? _columnNanoseconds
        : Scales.NanosecondsPerDivision[TimeBase] * (double)Scales.DivisionsAcross / Scales.Columns;

    private MessageText? Measures(int channel)
    {
        var name = MessageArgument.Raw("channel", ChannelNames[channel]);
        Message? message = null;
        if (_data is not null && HasCapture && IsShown(channel))
        {
            message = !_capturedGrounded[channel]
                ? new Message("core.ui.oscilloscope.unprobed", name)
                : new Message("core.ui.oscilloscope.measures", name,
                    MessageArgument.Quantity("frequency", _frequency[channel], new Unit("Hz")),
                    MessageArgument.Quantity("rise", _rise[channel] * 1e-9, new Unit("s"), 1),
                    MessageArgument.Quantity("highest", _highest[channel], new Unit("V")),
                    MessageArgument.Quantity("lowest", _lowest[channel], new Unit("V")),
                    MessageArgument.Quantity("dip", _dip[channel], new Unit("V")));
        }

        return Text(channel == 0 ? "measures-1" : "measures-2", message);
    }

    /// <summary>A snapshot: the settings and the capture of the first oscilloscope placed.</summary>
    public void OnSnapshot(Snapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var part = snapshot.Topology.Parts
            .Where(part => part.Part.PartId == OscilloscopeReading.PartId && part.Standing == PartStanding.Installed && part.Data.Reading is not null)
            .MinBy(part => part.Part.Id);
        if (part?.Data.Reading is { } layout)
        {
            Follow(part.Part.Id, part.Data);
            for (var i = 0; i < part.Data.Controls.Count && i < part.ControlValues.Length; i++)
            {
                var id = part.Data.Controls[i].Id;
                if (snapshot.LastCommandId >= _sent.GetValueOrDefault(id))
                    _values[id] = part.ControlValues[i];
            }

            if (snapshot.IsPowered)
                Read(new OscilloscopeReading(layout, snapshot.Readings.Slice(part.ReadingOffset, layout.Size)));
            else
                HasCapture = false;
            Show();
            return;
        }

        if (_data is null)
            return;
        _data = null;
        HasCapture = false;
        Show();
    }

    /// <summary>The oscilloscope it follows: its id in the build, its data and the values of its controls.</summary>
    public void Follow(int placedId, PartData data, IReadOnlyList<int>? values = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (_data is null || placedId != _placedId)
        {
            _values.Clear();
            _sent.Clear();
            _gesture = null;
            foreach (var control in data.Controls)
                _values[control.Id] = control.InitialValue;
        }

        (_placedId, _data) = (placedId, data);
        for (var i = 0; i < data.Controls.Count && i < values?.Count; i++)
            _values[data.Controls[i].Id] = values[i];
    }

    /// <summary>A reading of the oscilloscope followed.</summary>
    public void Read(OscilloscopeReading reading)
    {
        HasCapture = reading.Capture > 0;
        State = reading.State;
        TriggerColumn = reading.TriggerColumn;
        _columnNanoseconds = reading.ColumnNanoseconds;
        for (var channel = 0; channel < 2; channel++)
        {
            reading.Lows(channel).CopyTo(_lows[channel]);
            reading.Highs(channel).CopyTo(_highs[channel]);
            _frequency[channel] = reading.Frequency(channel);
            _rise[channel] = reading.RiseNanoseconds(channel);
            _highest[channel] = reading.Highest(channel);
            _lowest[channel] = reading.Lowest(channel);
            _period[channel] = reading.PeriodNanoseconds(channel);
            _dip[channel] = reading.CapturedDip(channel);
            _grounded[channel] = reading.Grounded(channel);
            _capturedGrounded[channel] = reading.CapturedGrounded(channel);
        }

        Show();
    }

    [RelayCommand]
    private void TimeBaseDown() => SetTimeBase(TimeBase - 1);

    [RelayCommand]
    private void TimeBaseUp() => SetTimeBase(TimeBase + 1);

    [RelayCommand]
    private void Scale1Down() => Set(Of(0, "scale"), Scale(0) - 1);

    [RelayCommand]
    private void Scale1Up() => Set(Of(0, "scale"), Scale(0) + 1);

    [RelayCommand]
    private void Scale2Down() => Set(Of(1, "scale"), Scale(1) - 1);

    [RelayCommand]
    private void Scale2Up() => Set(Of(1, "scale"), Scale(1) + 1);

    [RelayCommand]
    private void ToggleShown1() => Set(Of(0, "shown"), IsShown(0) ? 0 : 1);

    [RelayCommand]
    private void ToggleShown2() => Set(Of(1, "shown"), IsShown(1) ? 0 : 1);

    [RelayCommand]
    private void ToggleSource() => Set(SourceId, 1 - Source);

    [RelayCommand]
    private void ToggleEdge() => Set(EdgeId, 1 - Edge);

    [RelayCommand]
    private void ChooseAuto() => Set(ModeId, AutoMode);

    [RelayCommand]
    private void ChooseNormal() => Set(ModeId, NormalMode);

    [RelayCommand]
    private void ChooseSingle() => Set(ModeId, SingleMode);

    /// <summary>The push-button, pressed and let go: a Single capture held makes way for the next.</summary>
    [RelayCommand]
    private void Arm()
    {
        Set(ArmId, 1);
        Set(ArmId, 0);
    }

    [RelayCommand]
    private void NextCursors()
    {
        Cursors = (CursorKind)(((int)Cursors + 1) % 3);
        Show();
    }

    /// <summary>
    /// Frames the signal by itself: a few periods of the source (or of the other channel when the source shows none), each
    /// channel with a signal whole and in its own half of the screen when there are two, the trigger halfway up it, in Auto.
    /// With no signal yet, it only sets Auto.
    /// </summary>
    [RelayCommand]
    public void AutoFrame()
    {
        if (_data is null)
            return;
        Set(ModeId, AutoMode);

        bool Live(int channel) => _grounded[channel] && (_frequency[channel] > 0 || _period[channel] > 0);
        var source = Live(Source) ? Source : 1 - Source;
        if (!Live(source))
            return;

        Set(SourceId, source);
        var period = _frequency[source] > 0 ? 1e9 / _frequency[source] : _period[source];
        var timeBase = 0;
        while (timeBase < Scales.NanosecondsPerDivision.Length - 1 && Scales.NanosecondsPerDivision[timeBase] < period / 5)
            timeBase++;
        SetTimeBase(timeBase);
        SetTriggerPosition(20);

        var both = Live(0) && Live(1);
        for (var channel = 0; channel < 2; channel++)
        {
            if (!Live(channel))
                continue;
            Set(Of(channel, "shown"), 1);
            var (low, high) = (_lowest[channel], _highest[channel]);
            // A capture too short or too long to hold both levels: the signal is a logic one.
            if (high - low < 1)
                (low, high) = (Math.Min(low, 0), Math.Max(high, 5));
            var room = both ? 3.0 : 6.0;
            var scale = 0;
            while (scale < Scales.VoltsPerDivision.Length - 1 && (high - low) / Scales.VoltsPerDivision[scale] > room)
                scale++;
            Set(Of(channel, "scale"), scale);
            var middle = (low + high) / 2;
            var centre = !both ? 4.0 : channel == 0 ? 6.0 : 2.0;
            SetPosition(channel, Steps(centre - middle / Scales.VoltsPerDivision[scale], Scales.DivisionsPerPositionStep));
            if (channel == source)
                SetLevel(Steps(middle, Scales.VoltsPerLevelStep));
        }
    }

    public void SetTimeBase(int position) => Set(TimeBaseId, Math.Clamp(position, 0, Scales.NanosecondsPerDivision.Length - 1));

    private void SetPosition(int channel, int steps) => Set(Of(channel, "position"), Math.Clamp(steps, 0, Scales.LastPosition));

    private void SetLevel(int steps) => Set(LevelId, Math.Clamp(steps, 0, Scales.LastLevel));

    private void SetTriggerPosition(int percent) => Set(TriggerPositionId, Math.Clamp(percent, 0, Scales.LastTriggerPosition));

    private static int Steps(double value, double step) => (int)Math.Round(value / step, MidpointRounding.AwayFromZero);

    /// <summary>The wheel over the screen: away from the player looks closer, a shorter time a division.</summary>
    public void Wheel(double notches)
    {
        if (notches != 0)
            SetTimeBase(TimeBase - Math.Sign(notches));
    }

    /// <summary>
    /// The pointer pressed on the screen: it takes, in this order, a cursor, the trigger's level at the right edge, its
    /// place along the top, the trace under it, or else the whole image, to move it sideways.
    /// </summary>
    public void Press(double x, double y, double width, double height)
    {
        if (_data is null || width <= 0 || height <= 0)
            return;

        var target = Target.TriggerPosition;
        var index = 0;
        var start = TriggerPosition;
        if (CursorUnder(x, y, width, height) is { } cursor)
            (target, index) = (Target.Cursor, cursor);
        else if (x >= width - 3 * Reach && Math.Abs(y - LevelY(height)) <= 2 * Reach)
            target = Target.Level;
        else if (!(y <= 2 * Reach && Math.Abs(x - width * TriggerPosition / 100.0) <= 2 * Reach) && TraceUnder(x, y, width, height) is { } channel)
            (target, index, start) = (Target.Trace, channel, Position(channel));

        _gesture = new Gesture(target, index, x, y, start);
    }

    /// <summary>The pointer moved with something taken.</summary>
    public void Drag(double x, double y, double width, double height)
    {
        if (_gesture is not { } gesture || width <= 0 || height <= 0)
            return;

        var division = height / Scales.DivisionsUp;
        switch (gesture.Target)
        {
            case Target.Cursor when Cursors == CursorKind.Time:
                _timeCursors[gesture.Index] = Math.Clamp(x / width, 0, 1);
                Show();
                break;
            case Target.Cursor:
                _voltageCursors[gesture.Index] = Math.Clamp(1 - y / height, 0, 1);
                Show();
                break;
            case Target.Level:
                var volts = ((height - y) / division - ZeroDivisions(Source)) * VoltsPerDivision(Source);
                SetLevel(Steps(volts, Scales.VoltsPerLevelStep));
                break;
            case Target.Trace:
                SetPosition(gesture.Index, gesture.Start + Steps((gesture.Y - y) / division, Scales.DivisionsPerPositionStep));
                break;
            default:
                SetTriggerPosition(gesture.Start + Steps((x - gesture.X) / width, 0.01));
                break;
        }
    }

    public void Release() => _gesture = null;

    /// <summary>Where the trigger's level is on the screen, from the top, on the source channel.</summary>
    public double LevelY(double height) => Math.Clamp(
        height - (ZeroDivisions(Source) + LevelVolts / VoltsPerDivision(Source)) * height / Scales.DivisionsUp, 0, height);

    private int? CursorUnder(double x, double y, double width, double height)
    {
        if (Cursors == CursorKind.Off)
            return null;
        double Away(int i) => Cursors == CursorKind.Time
            ? Math.Abs(x - _timeCursors[i] * width)
            : Math.Abs(y - (1 - _voltageCursors[i]) * height);
        var nearest = Away(0) <= Away(1) ? 0 : 1;
        return Away(nearest) <= Reach ? nearest : null;
    }

    private int? TraceUnder(double x, double y, double width, double height)
    {
        if (!HasCapture)
            return null;
        var column = (int)(x / width * Scales.Columns);
        var spread = (int)Math.Ceiling(Reach / width * Scales.Columns);
        for (var channel = 0; channel < 2; channel++)
        {
            if (!IsShown(channel))
                continue;
            var (low, high) = (double.MaxValue, double.MinValue);
            for (var k = Math.Max(0, column - spread); k <= Math.Min(Scales.Columns - 1, column + spread); k++)
                (low, high) = (Math.Min(low, _lows[channel][k]), Math.Max(high, _highs[channel][k]));
            double Y(double volts) => Math.Clamp(height - (ZeroDivisions(channel) + volts / VoltsPerDivision(channel)) * height / Scales.DivisionsUp, 0, height);
            if (y >= Y(high) - Reach && y <= Y(low) + Reach)
                return channel;
        }

        return null;
    }

    private static string Of(int channel, string setting) => (channel, setting) switch
    {
        (0, "scale") => "ch1-scale",
        (1, "scale") => "ch2-scale",
        (0, "position") => "ch1-position",
        (1, "position") => "ch2-position",
        (0, "shown") => "ch1-shown",
        _ => "ch2-shown",
    };

    private int Get(string id) => _values.GetValueOrDefault(id);

    private void Set(string id, int value)
    {
        if (_data is null || Control(id) is not { } control || value < 0 || value >= control.ValueCount || value == Get(id))
            return;
        var placedId = _placedId;
        _sent[id] = _channels.Send(command => new SetControl(command, placedId, id, value));
        _values[id] = value;
        Show();
    }

    private ControlData? Control(string id) => _data?.Controls.FirstOrDefault(control => control.Id == id);

    private string PositionKey(string id) => Control(id)!.PositionKeys[Get(id)];

    private MessageText? PositionName(string id) => Text(id, _data is null ? null : new Message(PositionKey(id)));

    /// <summary>The text kept under a name, made again only when what it says changes; none for no message.</summary>
    private MessageText? Text(string name, Message? message)
    {
        var kept = _texts.TryGetValue(name, out var text);
        if (message is null)
        {
            if (kept)
            {
                text.Text.Dispose();
                _texts.Remove(name);
            }

            return null;
        }

        if (kept && text.Message.Key == message.Key && text.Message.Arguments.SequenceEqual(message.Arguments))
            return text.Text;
        if (kept)
            text.Text.Dispose();
        var made = new MessageText(_localizer, message);
        _texts[name] = (message, made);
        return made;
    }

    private void Show()
    {
        // Every property at once: each is made from the same few values, and a text keeps itself while it says the same.
        OnPropertyChanged(string.Empty);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        foreach (var (_, text) in _texts.Values)
            text.Dispose();
        _texts.Clear();
    }

    private enum Target
    {
        Cursor,
        Level,
        TriggerPosition,
        Trace,
    }

    private sealed record Gesture(Target Target, int Index, double X, double Y, int Start);
}
