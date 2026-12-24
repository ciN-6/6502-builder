using static RetroComputer.Integration.Tests.LcdTechBench;

namespace RetroComputer.Integration.Tests;

/// <summary>The reference builds made by a recipe, each from the build of the tech before it.</summary>
internal static class ReferenceBuildRecipes
{
    /// <summary>The ids of what <em>Quiet power</em> adds.</summary>
    public const int Scope = 900_100, Capacitor = 800;

    private const int Board = 93;

    /// <summary>The lines the explanation of <em>Quiet power</em> has the player add, right after the display is cleared.</summary>
    public const string FullBlock = """

          lda #$00
          sta PORTB
          lda #$ff
          jsr print_char

        """;

    private const string Clear = "  lda #%00000001  ; clear the display\n  jsr lcd_instruction\n";

    /// <summary>
    /// <em>Quiet power</em>: <em>RAM for the stack</em> with the full block before "Hello, ", a capacitor from one rail to
    /// the other beside the 65C22, and the oscilloscope, CH1 on the LCD's E and CH2 on PB7, set as the explanation says.
    /// </summary>
    public static readonly ReferenceBuildRecipe QuietPower = new()
    {
        Career = "quiet-power",
        From = "ram-for-stack",
        Tech = "core.quiet-power",
        Met =
        [
            ("core.ram-for-stack", "core.subroutines", "work-units-per-second", 1.0),
            ("core.ram-for-stack", "core.whole-message{message=\"Hello, \\nworld!\"}", "work-units-per-second", 0.3125),
        ],
        Program = program => Replaced(program, Clear, Clear + FullBlock.ReplaceLineEndings("\n")),
        Parts =
        [
            new(Capacitor, "core.capacitor-100n", 0, 0, Board, ["bp13", "bn13"]),
            new(Scope, "core.oscilloscope", 7400, 2600, Board, ["h18", "bn16", "h26", "bn22"], "100-mhz"),
        ],
        // 10 ns/div, 1 V/div on CH1, a Single capture triggered as PB7 rises.
        Controls = [(Scope, "timebase", 3), (Scope, "ch1-scale", 1), (Scope, "trigger-source", 1), (Scope, "trigger-mode", 2)],
    };
}
