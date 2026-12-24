using System.Globalization;
using System.Text.RegularExpressions;
using RetroComputer.Game;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// Every pin the <c>pinout</c> figures of <em>A hard-wired NOP</em> and <em>A ROM full of instructions</em> highlight has its
/// expected connection declared in the tech's data, but the pins the text leaves to the player: the 65C22's CS1 and CS2B
/// (a problem, several answers work) and the NC of the 74HC1G00 (joined to nothing, which a declaration cannot say).
/// </summary>
public sealed partial class PinoutFiguresDeclareTheirConnectionsTests
{
    private static readonly Dictionary<string, HashSet<int>> Undeclared = new()
    {
        ["core.w65c22"] = [23, 24],
        ["core.74hc1g00"] = [5],
    };

    [GeneratedRegex(@"^```pinout (?<part>\S+) highlight=(?<pins>[\d,]+)\s*$", RegexOptions.Multiline)]
    private static partial Regex Figure();

    private static string CoreFolder => CoreMod.Loaded.Mods.Single(mod => mod.Id == "core").Folder;

    [Theory]
    [InlineData("core.hard-wired-nop")]
    [InlineData("core.rom-full-of-instructions")]
    [InlineData("core.ram-for-stack")]
    [InlineData("core.quiet-power")]
    public void Every_highlighted_pin_of_a_pinout_figure_is_declared_but_the_ones_left_to_a_problem(string techId)
    {
        var tech = CoreMod.Loaded.Techs.Techs.Single(each => each.Id == techId);
        var expected = tech.ExpectedConnections;
        Assert.NotNull(expected);
        var markdown = File.ReadAllText(Path.Combine(CoreFolder, "lang", "en", "techs", techId + ".md"));
        var figures = Figure().Matches(markdown);
        Assert.NotEmpty(figures);

        foreach (Match figure in figures)
        {
            var part = figure.Groups["part"].Value;
            foreach (var number in figure.Groups["pins"].Value.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var pin = int.Parse(number, CultureInfo.InvariantCulture);
                var undeclared = Undeclared.TryGetValue(part, out var left) && left.Contains(pin);
                Assert.True(
                    expected.TryGetPin(new PinRef(part, pin), out _) != undeclared,
                    $"{part}/{pin}: " + (undeclared ? "left to the player, it must stay undeclared." : "highlighted, it must be declared."));
            }
        }
    }

    [Fact]
    public void The_pins_left_to_a_problem_are_declared_in_no_tech()
    {
        foreach (var tech in CoreMod.Loaded.Techs.Techs.Where(tech => tech.ExpectedConnections is not null))
        {
            foreach (var (part, pins) in Undeclared)
            {
                foreach (var pin in pins)
                    Assert.False(tech.ExpectedConnections!.TryGetPin(new PinRef(part, pin), out _), $"{tech.Id} declares {part}/{pin}.");
            }
        }
    }

    [Fact]
    public void The_core_mod_loads_with_the_declarations_and_raises_no_error()
    {
        Assert.Empty(CoreMod.Loaded.Refused);
        Assert.Empty(CoreMod.Loaded.Conflicts);
        foreach (var id in new[] { "core.hard-wired-nop", "core.rom-full-of-instructions", "core.ram-for-stack", "core.quiet-power" })
            Assert.NotNull(CoreMod.Loaded.Techs.Techs.Single(tech => tech.Id == id).ExpectedConnections);
    }
}
