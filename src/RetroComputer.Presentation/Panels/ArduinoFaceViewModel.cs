using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Presentation.Instruments;

namespace RetroComputer.Presentation.Panels;

/// <summary>
/// The Arduino Mega's face: each of its pins with its live level, as its reading says, and the text of the fixed
/// sketch it runs, read only. It follows the first Arduino placed.
/// </summary>
public sealed class ArduinoFaceViewModel
{
    /// <summary>The sketch the Arduino Mega runs in the first milestone, supplied by the tech that hands it out.</summary>
    public const string SketchId = "core.bus-monitor";

    private PartData? _data;

    /// <param name="sketches">The sketches of the mods loaded; with none, the face shows no sketch.</param>
    public ArduinoFaceViewModel(Sketches? sketches = null) => Sketch = (sketches ?? Sketches.None).Text(SketchId) ?? "";

    /// <summary>The text of the sketch it runs, as its file holds it; empty if no mod supplies it.</summary>
    public string Sketch { get; }

    /// <summary>Its pins, by number, once an Arduino has been placed.</summary>
    public ObservableCollection<FacePin> Pins { get; } = [];

    /// <summary>A snapshot: the levels of the first Arduino placed, none read while the workbench is off.</summary>
    public void OnSnapshot(Snapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!BusMonitorReading.TryFind(snapshot.Topology, out var part))
            return;

        if (snapshot.IsPowered)
        {
            Read(part.Data, BusMonitorReading.Of(snapshot, part));
            return;
        }

        Lay(part.Data);
        foreach (var pin in Pins)
            pin.Level = PinLevel.NotRead;
    }

    /// <summary>A reading of the Arduino whose data is <paramref name="data"/>: each pin takes its level.</summary>
    public void Read(PartData data, BusMonitorReading reading)
    {
        Lay(data);
        foreach (var pin in Pins)
            pin.Level = pin.Number <= reading.PinCount ? reading.Level(pin.Number) : PinLevel.NotRead;
    }

    private void Lay(PartData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (ReferenceEquals(data, _data))
            return;
        _data = data;
        Pins.Clear();
        foreach (var pin in data.Pins)
            Pins.Add(new FacePin(pin.Number, pin.Name));
    }
}

/// <summary>A pin on an instrument's face: its number, its silkscreen name, never translated, and its live level.</summary>
public sealed partial class FacePin(int number, string name) : ObservableObject
{
    public int Number { get; } = number;

    public string Name { get; } = name;

    /// <summary>Its level as the instrument reads it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHigh), nameof(IsLow), nameof(IsNotRead))]
    public partial PinLevel Level { get; set; }

    public bool IsHigh => Level == PinLevel.High;

    public bool IsLow => Level == PinLevel.Low;

    public bool IsNotRead => Level == PinLevel.NotRead;
}
