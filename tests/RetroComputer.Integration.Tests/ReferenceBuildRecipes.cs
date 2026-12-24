using static RetroComputer.Integration.Tests.LcdTechBench;

namespace RetroComputer.Integration.Tests;

/// <summary>The reference builds made by a recipe, each from the build of the tech before it.</summary>
internal static class ReferenceBuildRecipes
{
    /// <summary>The ids of what <em>Quiet power</em> adds.</summary>
    public const int Scope = 900_100, Capacitor = 800;

    /// <summary>The ids of what <em>A clean 1 MHz clock</em> adds.</summary>
    public const int Oscillator = 850, OscillatorVcc = 851, OscillatorGround = 852, OscillatorOut = 853;

    private const int Board = 93, FirstBoard = 1, ArduinoClockWire = 66;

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

    /// <summary>
    /// <em>A clean 1 MHz clock</em>: <em>Quiet power</em> with the crystal oscillator in the clock module's place, a short
    /// straight wire from its OUT to PHI2, and CH1 moved to PHI2, its ground on the rail just above.
    /// </summary>
    public static readonly ReferenceBuildRecipe CleanClock = new()
    {
        Career = "clean-clock",
        From = "quiet-power",
        Tech = "core.clean-clock",
        Met = [("core.quiet-power", "core.whole-message{message=\"\u2588Hello, \\nworld!\"}", "work-units-per-second", 0.1875)],
        // The clock module and its three wires.
        Removed = [4, 30, 31, 32],
        Parts =
        [
            new(Oscillator, "core.crystal-oscillator-1mhz", 0, 0, FirstBoard, ["f38", "f44", "e44", "e38"]),
        ],
        // The column of PHI2 is full: the Arduino's wire moves from it to the 65C22's PHI2, the same signal, and leaves
        // its hole to the tip of CH1.
        Replugged = [(ArduinoClockWire, Board, "b25")],
        Moved = [(Scope, 1, FirstBoard, "b13"), (Scope, 2, FirstBoard, "tn10")],
        Wires =
        [
            new(OscillatorVcc, FirstBoard, "a38", FirstBoard, "tp32"),
            new(OscillatorGround, FirstBoard, "j44", FirstBoard, "bn37"),
            new(OscillatorOut, FirstBoard, "a44", FirstBoard, "a13"),
        ],
        // 50 ns/div, 2 V/div on CH1, a Normal capture at each rise of the clock. CH2 stays where it was.
        Controls = [(Scope, "timebase", 5), (Scope, "ch1-scale", 2), (Scope, "trigger-source", 0), (Scope, "trigger-mode", 1)],
    };
}
