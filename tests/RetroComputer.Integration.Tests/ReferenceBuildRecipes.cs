using static RetroComputer.Integration.Tests.LcdTechBench;

namespace RetroComputer.Integration.Tests;

/// <summary>The reference builds made by a recipe, each from the build of the tech before it.</summary>
internal static class ReferenceBuildRecipes
{
    /// <summary>The ids of what <em>Quiet power</em> adds.</summary>
    public const int OscilloscopeId = 900_100, Capacitor = 800;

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
            new(OscilloscopeId, "core.oscilloscope", 7400, 2600, Board, ["h18", "bn16", "h26", "bn22"], "100-mhz"),
        ],
        // 10 ns/div, 1 V/div on CH1, a Single capture triggered as PB7 rises.
        Controls = [(OscilloscopeId, "timebase", 3), (OscilloscopeId, "ch1-scale", 1), (OscilloscopeId, "trigger-source", 1), (OscilloscopeId, "trigger-mode", 2)],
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
        Moved = [(OscilloscopeId, 1, FirstBoard, "b13"), (OscilloscopeId, 2, FirstBoard, "tn10")],
        Wires =
        [
            new(OscillatorVcc, FirstBoard, "a38", FirstBoard, "tp32"),
            new(OscillatorGround, FirstBoard, "j44", FirstBoard, "bn37"),
            new(OscillatorOut, FirstBoard, "a44", FirstBoard, "a13"),
        ],
        // 50 ns/div, 2 V/div on CH1, a Normal capture at each rise of the clock. CH2 stays where it was.
        Controls = [(OscilloscopeId, "timebase", 5), (OscilloscopeId, "ch1-scale", 2), (OscilloscopeId, "trigger-source", 0), (OscilloscopeId, "trigger-mode", 1)],
    };

    /// <summary>
    /// The routine the explanation of <em>Waiting on the LCD</em> has the player write: port B as inputs, RW then E, the Busy
    /// flag read on DB7 until it falls, port B back as outputs, and A kept on the stack.
    /// </summary>
    public const string LcdWait = """
        lcd_wait:
          pha
          lda #%00000000  ; port B: inputs
          sta DDRB
        lcd_busy:
          lda #RW
          sta PORTA
          lda #(RW | E)
          sta PORTA
          lda PORTB
          and #%10000000  ; the Busy flag, on DB7
          bne lcd_busy

          lda #RW
          sta PORTA
          lda #%11111111  ; port B: outputs again
          sta DDRB
          pla
          rts

        """;

    /// <summary>The program of <em>Quiet power</em> without the four lines of the full block, as the first step leaves it.</summary>
    public static string WithoutFullBlock(string program) =>
        Replaced(program, FullBlock.ReplaceLineEndings("\n") + "\n", "");

    /// <summary>A program whose two subroutines of the LCD each start with the same lines.</summary>
    public static string AtTheStartOfEachSubroutine(string program, string lines) =>
        Replaced(Replaced(program, "lcd_instruction:\n", "lcd_instruction:\n" + lines), "print_char:\n", "print_char:\n" + lines);

    /// <summary>A program that waits for the Busy flag before each byte it sends to the LCD.</summary>
    public static string WaitingForTheBusyFlag(string program) =>
        Replaced(AtTheStartOfEachSubroutine(program, "  jsr lcd_wait\n"), "  .org $fffc", LcdWait.ReplaceLineEndings("\n") + "\n  .org $fffc");

    /// <summary>
    /// <em>Waiting on the LCD</em>: <em>A clean 1 MHz clock</em> with a program that sends "Hello, " without the full block
    /// and waits for the Busy flag, and CH1 back on the LCD's E, set to keep one capture of the send.
    /// </summary>
    public static readonly ReferenceBuildRecipe WaitingOnLcd = new()
    {
        Career = "waiting-on-lcd",
        From = "clean-clock",
        Tech = "core.waiting-on-lcd",
        Met =
        [
            ("core.clean-clock", "core.clean-clock", "work-units-per-second", 1_000_000.0),
            ("core.clean-clock", "core.ringing-clock", "work-units-per-second", 1_000_000.0),
        ],
        Program = program => WaitingForTheBusyFlag(WithoutFullBlock(program)),
        Moved = [(OscilloscopeId, 1, Board, "h18"), (OscilloscopeId, 2, Board, "bn16")],
        // 5 ms/div, 2 V/div and source CH1 as they were, a Single capture triggered as E rises.
        Controls = [(OscilloscopeId, "timebase", 20), (OscilloscopeId, "trigger-mode", 2)],
    };

    /// <summary>The loop the explanation of <em>A message in memory</em> has the player write in place of the character by character sends.</summary>
    public const string PrintLoop = """
          ldx #0
        print:
          lda message,x
          beq loop
          jsr print_char
          inx
          jmp print

        """;

    /// <summary>"6502", spaces up to the 40 characters of a line of the LCD, then "Builder", on the second line.</summary>
    public static readonly string PaddedMessage = "6502" + new string(' ', 36) + "Builder";

    /// <summary>The line that puts a text in memory, ended by a zero.</summary>
    public static string Asciiz(string text) => $"message: .asciiz \"{text}\"\n";

    /// <summary>
    /// The program of <em>Waiting on the LCD</em> with its sends of "Hello, world!", from the "H" to the "!", replaced by
    /// <paramref name="loop"/>, and <paramref name="text"/> put after the <c>jmp loop</c> the program ends on.
    /// </summary>
    public static string PrintingFromMemory(string program, string text, string? loop = null)
    {
        const string First = "  lda #\"H\"\n", End = "loop:\n  jmp loop\n\n";
        var from = program.IndexOf(First, StringComparison.Ordinal);
        var to = program.IndexOf(End, StringComparison.Ordinal);
        Assert.InRange(from, 0, to);
        var looping = program[..from] + (loop ?? PrintLoop.ReplaceLineEndings("\n") + "\n") + program[to..];
        return Replaced(looping, End, End + Asciiz(text) + "\n");
    }

    /// <summary>
    /// <em>A message in memory</em>: <em>Waiting on the LCD</em> with a program that prints a text kept in memory, padded so
    /// that "Builder" starts the second line. The bench does not change.
    /// </summary>
    public static readonly ReferenceBuildRecipe MessageInMemory = new()
    {
        Career = "message-in-memory",
        From = "waiting-on-lcd",
        Tech = "core.message-in-memory",
        Met = [("core.waiting-on-lcd", "core.whole-message{message=\"Hello, \\nworld!\"}", "work-units-per-second", 4028.0)],
        Program = program => PrintingFromMemory(program, PaddedMessage),
    };
}
