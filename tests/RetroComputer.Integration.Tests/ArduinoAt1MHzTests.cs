using System.Text.Json;
using RetroComputer.Game.Logic;
using RetroComputer.Modding;
using RetroComputer.Testing.Shared;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// The Arduino Mega on <em>Assembly</em>'s reference build clocked at 1 MHz, far past what its sketch follows: it logs
/// one cycle in a hundred, each as the build had it.
/// </summary>
public sealed class ArduinoAt1MHzTests
{
    /// <summary>How many cycles the Arduino's ring holds.</summary>
    private const int Ring = 64;

    [Fact]
    public void It_reads_one_cycle_in_100_each_right_and_counts_the_99_it_misses()
    {
        using var rig = new ReferenceBuildRig(ReferenceBuildRig.Assembly);
        var rom = Rom();
        var (count, missed) = Counts(rig.Slice(snapshot: true)!);
        var romReads = 0;

        for (var slice = 0; slice < 10; slice++)
        {
            var snapshot = rig.Slice(snapshot: true)!;
            var (countNow, missedNow) = Counts(snapshot);
            // 4,000 cycles a slice: 40 read, and 99 missed for each.
            Assert.Equal(40, countNow - count);
            Assert.Equal(40 * 99, missedNow - missed);

            var reading = Reading(snapshot, out var layout);
            for (var k = count; k < countNow; k++)
            {
                var slot = (int)(k % Ring);
                var address = (int)reading[layout.Offset("address") + slot];
                var data = (int)reading[layout.Offset("data") + slot];
                var isRead = reading[layout.Offset("rw") + slot] == 1;
                if (address >= 0x8000)
                {
                    Assert.True(isRead);
                    Assert.Equal(rom[address - 0x8000], data);
                    romReads++;
                }
                else
                {
                    // The program's only other access: its store of A into port B.
                    Assert.Equal((0x6000, false), (address, isRead));
                }
            }
            (count, missed) = (countNow, missedNow);
        }

        Assert.True(romReads > 300, $"{romReads} reads of the ROM");
    }

    /// <summary>The Arduino's reading in the snapshot, and its layout.</summary>
    private static ReadOnlySpan<double> Reading(Snapshot snapshot, out ReadingLayout layout)
    {
        var arduino = snapshot.Topology.Parts.Single(part => part.Part.PartId == "core.arduino-mega");
        layout = arduino.Data.Reading!;
        return snapshot.Readings.Slice(arduino.ReadingOffset, layout.Size);
    }

    /// <summary>How many cycles it has read, and how many it had missed when it read the last one.</summary>
    private static (long Count, long Missed) Counts(Snapshot snapshot)
    {
        var reading = Reading(snapshot, out var layout);
        var count = (long)reading[layout.Offset("count")];
        var last = (int)((count - 1) % Ring);
        return (count, (long)reading[layout.Offset("missed") + last]);
    }

    /// <summary>The bytes of the build's EEPROM, at $8000.</summary>
    private static byte[] Rom()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "ReferenceBuilds", ReferenceBuildRig.Assembly, "workbenches", "main.json");
        using var workbench = JsonDocument.Parse(File.ReadAllText(path));
        return workbench.RootElement.GetProperty("parts").EnumerateArray()
            .Where(part => part.GetProperty("part").GetString() == "core.at28c256")
            .Select(part => part.GetProperty("content").GetBytesFromBase64())
            .Single();
    }
}
