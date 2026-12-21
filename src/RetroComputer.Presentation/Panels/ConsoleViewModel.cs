using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroComputer.Game.Logic;
using RetroComputer.Presentation.Instruments;
using RetroComputer.Presentation.Localization;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The Console: what the Arduino Mega's sketch prints, one line per bus cycle, as the sketch formats it. At each
/// snapshot it takes from the Arduino's ring the cycles it has not seen yet, by the reading's count. When the count
/// jumped further than the ring holds, a translated line says how many cycles it missed. It keeps its last
/// <see cref="Capacity"/> lines and saves nothing. The player can clear it: the cycles already read do not come
/// back, only the ones after.
/// </summary>
public sealed partial class ConsoleViewModel : IDisposable
{
    /// <summary>How many lines it keeps, the oldest dropped first.</summary>
    public const int Capacity = 500;

    /// <summary>The key of the line saying how many cycles were missed, with the number as <c>count</c>.</summary>
    public const string MissedKey = "core.ui.console.missed";

    private readonly Localizer _localizer;

    /// <summary>The Arduino it follows, by placed id; a new one starts its count over.</summary>
    private int _partId = -1;

    /// <summary>How many cycles of the Arduino's count it has printed or counted as missed.</summary>
    private long _seen;

    private long _simulatedTime;

    public ConsoleViewModel(Localizer localizer)
    {
        _localizer = localizer;
        _localizer.LanguageChanged += OnLanguageChanged;
    }

    /// <summary>The lines shown, the oldest first.</summary>
    public ObservableCollection<ConsoleLine> Lines { get; } = [];

    /// <summary>A snapshot: the new cycles of the first Arduino placed, if one is.</summary>
    public void OnSnapshot(Snapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!BusMonitorReading.TryFind(snapshot.Topology, out var part))
            return;

        // Another Arduino, or the workbench powered on again: its count starts over.
        if (part.Part.Id != _partId || snapshot.SimulatedTime < _simulatedTime)
            _seen = 0;
        _partId = part.Part.Id;
        _simulatedTime = snapshot.SimulatedTime;
        Read(BusMonitorReading.Of(snapshot, part));
    }

    /// <summary>
    /// A reading of the Arduino it follows: a line for each cycle past the last one seen, after a line saying how
    /// many were missed if the ring no longer holds them all. A count lower than the last seen starts over.
    /// </summary>
    public void Read(BusMonitorReading reading)
    {
        var count = reading.Count;
        if (count < _seen)
            _seen = 0;
        if (count == _seen)
            return;

        var first = _seen + 1;
        if (count - _seen > reading.RingLength)
        {
            first = count - reading.RingLength + 1;
            var missed = first - _seen - 1;
            Add(ConsoleLine.Note(new Message(MissedKey, MessageArgument.Number("count", missed)), _localizer));
        }

        for (var cycle = first; cycle <= count; cycle++)
            Add(ConsoleLine.Printed(reading.Cycle(cycle).Line));
        _seen = count;
    }

    /// <summary>Empties the lines. The cycles seen stay seen: the next new cycle prints, with no note of missed ones.</summary>
    [RelayCommand]
    private void Clear() => Lines.Clear();

    public void Dispose() => _localizer.LanguageChanged -= OnLanguageChanged;

    private void Add(ConsoleLine line)
    {
        if (Lines.Count == Capacity)
            Lines.RemoveAt(0);
        Lines.Add(line);
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        foreach (var line in Lines)
            line.Translate(_localizer);
    }
}

/// <summary>
/// A line of the Console: printed by the instrument, a raw text never translated, or a note of the game's, a message
/// translated again when the language changes.
/// </summary>
public sealed partial class ConsoleLine : ObservableObject
{
    private readonly Message? _note;

    private ConsoleLine(string text, Message? note)
    {
        Text = text;
        _note = note;
    }

    /// <summary>Its text, in the current language for a note.</summary>
    [ObservableProperty]
    public partial string Text { get; private set; }

    /// <summary>Whether the game wrote it rather than the instrument.</summary>
    public bool IsNote => _note is not null;

    internal static ConsoleLine Printed(string text) => new(text, null);

    internal static ConsoleLine Note(Message message, Localizer localizer) => new(localizer.Format(message), message);

    internal void Translate(Localizer localizer)
    {
        if (_note is not null)
            Text = localizer.Format(_note);
    }
}
