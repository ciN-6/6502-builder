using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Instruments;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.Presentation.Tests;

/// <summary>The Arduino Mega's face: its pins with their live levels, and the fixed sketch it runs.</summary>
public sealed class ArduinoFaceTests
{
    private static BusMonitorReading Levels(params (int Pin, double Level)[] levels)
    {
        var values = new double[ArduinoMega.Reading.Size];
        values.AsSpan(ArduinoMega.LevelsOffset, ArduinoMega.PinCount).Fill(ArduinoMega.NotRead);
        foreach (var (pin, level) in levels)
            values[ArduinoMega.LevelsOffset + pin - 1] = level;
        return new BusMonitorReading(ArduinoMega.Reading, values);
    }

    [Fact]
    public void Each_pin_shows_its_silkscreen_name_and_the_level_the_reading_gives_it()
    {
        var face = new ArduinoFaceViewModel();

        face.Read(ArduinoMega.Data, Levels((ArduinoMega.Clock, 1), (22, 0)));

        Assert.Equal(ArduinoMega.PinCount, face.Pins.Count);
        Assert.Equal(ArduinoMega.PinNames, face.Pins.Select(pin => pin.Name));
        Assert.Equal(PinLevel.High, face.Pins[ArduinoMega.Clock - 1].Level);
        Assert.True(face.Pins[ArduinoMega.Clock - 1].IsHigh);
        Assert.Equal(PinLevel.Low, face.Pins[22 - 1].Level);
        Assert.Equal(PinLevel.NotRead, face.Pins[1 - 1].Level);
    }

    [Fact]
    public void Levels_follow_the_readings_on_the_same_pins()
    {
        var face = new ArduinoFaceViewModel();
        face.Read(ArduinoMega.Data, Levels((ArduinoMega.Clock, 1)));
        var clock = face.Pins[ArduinoMega.Clock - 1];
        var changes = 0;
        clock.PropertyChanged += (_, _) => changes++;

        face.Read(ArduinoMega.Data, Levels((ArduinoMega.Clock, 0)));

        Assert.Same(clock, face.Pins[ArduinoMega.Clock - 1]);
        Assert.Equal(PinLevel.Low, clock.Level);
        Assert.NotEqual(0, changes);
    }

    [Fact]
    public void It_shows_the_bus_monitor_sketch_the_mods_supply_the_last_mod_loaded_winning()
    {
        using var folder = new TemporaryFolder();
        folder.Write("core/sketches/core.bus-monitor.ino", "void loop() {\r\n}\r\n");
        folder.Write("core/sketches/core.other.ino", "other");
        folder.Write("later/sketches/core.bus-monitor.ino", "void setup() {}\n");

        var first = Sketches.Load([Path.Combine(folder.Path, "core")]);
        var both = Sketches.Load([Path.Combine(folder.Path, "core"), Path.Combine(folder.Path, "later")]);

        Assert.Equal(["core.bus-monitor", "core.other"], first.Ids);
        Assert.Equal("void loop() {\n}\n", new ArduinoFaceViewModel(first).Sketch);
        Assert.Equal("void setup() {}\n", new ArduinoFaceViewModel(both).Sketch);
        Assert.Equal("", new ArduinoFaceViewModel().Sketch);
    }
}
