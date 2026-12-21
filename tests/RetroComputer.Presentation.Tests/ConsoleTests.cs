using RetroComputer.Mods.Core;
using RetroComputer.Presentation.Instruments;
using RetroComputer.Presentation.Localization;
using RetroComputer.Presentation.Panels;

namespace RetroComputer.Presentation.Tests;

/// <summary>The Console printing the Arduino Mega's bus monitor sketch, from readings written as the sketch writes them.</summary>
public sealed class ConsoleTests : IDisposable
{
    private readonly Localizer _localizer = new();
    private readonly ConsoleViewModel _console;

    /// <summary>What the sketch has read, cycle 1 first: its reading keeps only the last ones in its ring.</summary>
    private readonly List<BusCycle> _cycles = [];

    public ConsoleTests()
    {
        _localizer.AddTable("en", """{ "core.ui.console.missed": "… {count, plural, one {# cycle} other {# cycles}} missed" }""");
        _localizer.AddTable("fr", """{ "core.ui.console.missed": "… {count, plural, one {# cycle manqué} other {# cycles manqués}}" }""");
        _console = new ConsoleViewModel(_localizer);
    }

    public void Dispose() => _console.Dispose();

    /// <summary>The sketch reads <paramref name="count"/> more cycles, fetching NOPs from <c>$EAEA</c> on.</summary>
    private void Run(int count)
    {
        for (var n = 0; n < count; n++)
            _cycles.Add(new BusCycle(0xEAEA + _cycles.Count, 0xEA, IsRead: true));
    }

    /// <summary>The Arduino's reading as its sketch leaves it, handed to the Console as a snapshot would.</summary>
    private void Snapshot()
    {
        var values = new double[ArduinoMega.Reading.Size];
        values[ArduinoMega.CountOffset] = _cycles.Count;
        for (var k = Math.Max(1, _cycles.Count - ArduinoMega.RingLength + 1); k <= _cycles.Count; k++)
        {
            var slot = (k - 1) % ArduinoMega.RingLength;
            var cycle = _cycles[k - 1];
            values[ArduinoMega.AddressOffset + slot] = cycle.Address;
            values[ArduinoMega.DataOffset + slot] = cycle.Data;
            values[ArduinoMega.ReadWriteOffset + slot] = cycle.IsRead ? 1 : 0;
        }

        _console.Read(new BusMonitorReading(ArduinoMega.Reading, values));
    }

    private string[] Texts => [.. _console.Lines.Select(line => line.Text)];

    [Fact]
    public void A_line_is_the_sketch_s_address_bits_data_bits_then_address_and_data_in_hex_with_r_or_W()
    {
        _cycles.Add(new BusCycle(0xEAEA, 0xEA, IsRead: true));
        _cycles.Add(new BusCycle(0x6000, 0x42, IsRead: false));
        Snapshot();

        Assert.Equal(
            ["1110101011101010   11101010   eaea  r ea", "0110000000000000   01000010   6000  W 42"],
            Texts);
        Assert.All(_console.Lines, line => Assert.False(line.IsNote));
    }

    [Fact]
    public void Only_the_cycles_not_seen_yet_are_added()
    {
        Run(2);
        Snapshot();
        Snapshot();
        Run(3);
        Snapshot();

        Assert.Equal(5, _console.Lines.Count);
        Assert.Equal(_cycles.Select(cycle => cycle.Line), Texts);
    }

    [Fact]
    public void A_count_jumping_past_the_ring_adds_a_line_of_the_cycles_missed_then_the_ring()
    {
        Run(2);
        Snapshot();
        Run(ArduinoMega.RingLength + 10);
        Snapshot();

        Assert.Equal(2 + 1 + ArduinoMega.RingLength, _console.Lines.Count);
        var missed = _console.Lines[2];
        Assert.True(missed.IsNote);
        Assert.Equal("… 10 cycles missed", missed.Text);
        Assert.Equal(_cycles.Skip(12).Select(cycle => cycle.Line), Texts.Skip(3));
    }

    [Fact]
    public void The_line_of_cycles_missed_is_translated_again_when_the_language_changes()
    {
        Run(ArduinoMega.RingLength + 1);
        Snapshot();

        _localizer.Language = "fr";

        Assert.Equal("… 1 cycle manqué", _console.Lines[0].Text);
    }

    [Fact]
    public void It_keeps_its_last_500_lines()
    {
        for (var frame = 0; frame < 10; frame++)
        {
            Run(60);
            Snapshot();
        }

        Assert.Equal(ConsoleViewModel.Capacity, _console.Lines.Count);
        Assert.Equal(_cycles.Skip(100).Select(cycle => cycle.Line), Texts);
    }

    [Fact]
    public void A_count_starting_over_after_a_power_on_prints_from_its_first_cycle()
    {
        Run(5);
        Snapshot();
        _cycles.Clear();
        _cycles.Add(new BusCycle(0xFFFC, 0x00, IsRead: true));
        Snapshot();

        Assert.Equal(6, _console.Lines.Count);
        Assert.Equal("1111111111111100   00000000   fffc  r 00", _console.Lines[^1].Text);
    }

    [Fact]
    public void Clearing_empties_the_lines_and_only_the_cycles_after_it_print()
    {
        Run(3);
        Snapshot();

        _console.ClearCommand.Execute(null);

        Assert.Empty(_console.Lines);
        Snapshot();
        Assert.Empty(_console.Lines);
        Run(2);
        Snapshot();
        Assert.Equal(_cycles.Skip(3).Select(cycle => cycle.Line), Texts);
        Assert.All(_console.Lines, line => Assert.False(line.IsNote));
    }
}
