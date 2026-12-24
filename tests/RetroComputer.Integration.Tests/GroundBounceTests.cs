using RetroComputer.Game;
using System.Text.Json.Nodes;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;
using RetroComputer.Modding;
using static RetroComputer.Integration.Tests.LcdTechBench;

namespace RetroComputer.Integration.Tests;

/// <summary>
/// Ground bounce on a real build (ADR-0002): the reference build of <em>Hello, world! on one line</em>, running a program
/// that takes port B from <c>$00</c> to <c>$FF</c> to show a full block, the first character after an instruction. The 65C22's
/// ground jumps, E takes a false pulse and the block is lost, unless a capacitor lies within 20 holes of the chip.
/// </summary>
public sealed class GroundBounceTests : IDisposable
{
    private const int Board = 93, CapacitorId = 800;

    private readonly LcdTechBench _bench = new("core.hello-one-line", "hello-one-line", LcdOnTheBuild.Eight1);

    public void Dispose() => _bench.Dispose();

    private static string Shape => CoreMod.Loaded.Parts.TryGet("core.capacitor-100n", out var capacitor)
        ? ShapeFingerprint.Of(capacitor.Data)
        : throw new InvalidOperationException("The core mod has no capacitor.");

    /// <summary>Writes a byte of port B to the LCD, with RS as said: port A goes to RS, then RS and E, then RS.</summary>
    private static string Send(string rs) => $"""
          lda #{rs}
          sta PORTA
          lda #({rs} | E)
          sta PORTA
          lda #{rs}
          sta PORTA

        """;

    private static string Program(string block) => $"""
        PORTB = $6000
        PORTA = $6001
        DDRB  = $6002
        DDRA  = $6003

        E  = %10000000
        RS = %00100000

          .org $8000

        reset:
          lda #%11111111
          sta DDRB
          lda #%11100000
          sta DDRA

          lda #%00110000
          sta PORTB
        {Send("0")}
          lda #%00001110
          sta PORTB
        {Send("0")}
          lda #%00000110
          sta PORTB
        {Send("0")}
          lda #%00000001
          sta PORTB
        {Send("0")}
          lda #0
          sta PORTB
          lda #{block}
          sta PORTB
        {Send("RS")}
          lda #"H"
          sta PORTB
        {Send("RS")}
          lda #"i"
          sta PORTB
        {Send("RS")}
        loop:
          jmp loop

          .org $fffc
          .word reset
          .word $0000
        """;

    /// <summary>
    /// Runs it, with a capacitor planted across columns <paramref name="column"/> and the next one of the 65C22's breadboard,
    /// 100 mils apart from its pin in column 29 for each column past it, each lead wired to a rail, and gives the screen.
    /// </summary>
    private string Screen(string block = "$FF", int? column = null, string firstRail = "bp40", string secondRail = "bn40")
    {
        var career = _bench.Load(Program(block), fastClock: true, change: workbench =>
        {
            if (column is not { } at) return;
            workbench["parts"]!.AsArray().Add(JsonNode.Parse($$"""
                { "id": {{CapacitorId}}, "part": "core.capacitor-100n", "shape": "{{Shape}}", "x": 0, "y": 0, "pins": [
                  { "pin": 1, "holder": {{Board}}, "hole": "e{{at}}" }, { "pin": 2, "holder": {{Board}}, "hole": "e{{at + 1}}" } ] }
                """));
            workbench["wires"]!.AsArray().Add(Wire(801, $"a{at}", firstRail));
            workbench["wires"]!.AsArray().Add(Wire(802, $"a{at + 1}", secondRail));
        });
        var clock = new HandClock();
        var loop = new LogicLoop(CoreMod.Loaded.Parts, career, clock, () => 42, CoreMod.Loaded.Techs);

        var (screens, _) = Watch(loop, clock, LcdOnTheBuild.Eight1, seconds: 4);

        return screens[^1].Text;

        static JsonNode Wire(int id, string from, string to) => JsonNode.Parse($$"""
            { "id": {{id}}, "part": "core.wire", "shape": "078fbfbd9be8ae49",
              "from": { "plugs": [ { "part": {{Board}}, "hole": "{{from}}" } ] }, "to": { "plugs": [ { "part": {{Board}}, "hole": "{{to}}" } ] } }
            """)!;
    }

    [Fact]
    public void The_full_block_is_lost_and_the_rest_of_the_text_shows() => Assert.Equal("Hi", Screen());

    [Fact]
    public void Seven_outputs_going_up_do_nothing() => Assert.Equal("\u007FHi", Screen("$7F"));

    [Fact]
    public void With_a_capacitor_20_holes_from_the_65C22_the_block_shows() => Assert.Equal("\u00FFHi", Screen(column: 49));

    [Fact]
    public void With_the_capacitor_21_holes_away_it_is_lost() => Assert.Equal("Hi", Screen(column: 50));

    [Fact]
    public void A_capacitor_that_is_not_between_plus_and_minus_does_nothing() =>
        Assert.Equal("Hi", Screen(column: 35, firstRail: "bn40", secondRail: "bn45"));

    [Theory]
    [InlineData("hard-wired-nop")]
    [InlineData("rom-full-of-instructions")]
    [InlineData("rom-full-of-instructions-1g00")]
    [InlineData("assembly")]
    [InlineData("hello-one-line")]
    [InlineData("hello-two-lines")]
    [InlineData("subroutines-and-stack")]
    [InlineData("ram-for-stack")]
    [InlineData("ram-for-stack-74hc00")]
    [InlineData("quiet-power")]
    // At 1 MHz the program is at its end within milliseconds, and a second of it is a million cycles.
    [InlineData("clean-clock", 1)]
    [InlineData("waiting-on-lcd", 1)]
    [InlineData("message-in-memory", 1)]
    public void No_reference_build_ever_takes_a_false_pulse(string reference, int seconds = 40)
    {
        var pulses = new List<string>();
        using var bench = new LcdTechBench("core.hello-one-line", reference, LcdOnTheBuild.Eight1);
        var clock = new HandClock();
        var loop = new LogicLoop(Spied(pulses), bench.Load(), clock, () => 42, CoreMod.Loaded.Techs);

        Run(loop, clock, seconds);

        Assert.Empty(pulses);
    }

    /// <summary>The same spy on the build above that does bounce, so that an empty list means something.</summary>
    [Fact]
    public void A_build_that_bounces_is_seen_to()
    {
        var pulses = new List<string>();
        var clock = new HandClock();
        var loop = new LogicLoop(Spied(pulses), _bench.Load(Program("$FF"), fastClock: true), clock, () => 42, CoreMod.Loaded.Techs);

        Run(loop, clock, seconds: 4);

        Assert.Equal(["core.lcd-8x1 pin 6"], pulses);
    }

    private static void Run(LogicLoop loop, HandClock clock, int seconds)
    {
        loop.Send(new SetPower(1, On: true));
        loop.RunSlice();
        long simulated = 0;
        while (simulated < seconds * 1000 * Millisecond)
        {
            if (simulated == 200 * Millisecond) loop.Send(new SetControl(2, Button, "press", 1));
            if (simulated == 500 * Millisecond) loop.Send(new SetControl(3, Button, "press", 0));
            simulated = Slice(loop, clock).SimulatedTime;
        }
    }

    /// <summary>The core mod's parts, each chip noting the false pulses it takes.</summary>
    private static PartRegistry Spied(List<string> pulses)
    {
        var registry = new PartRegistry();
        foreach (var part in CoreMod.Loaded.Parts.Parts)
        {
            Func<IChip>? create = part.CreateChip() is null ? null : () => new Spy(part.CreateChip()!, part.Data.Id, pulses);
            registry.Register(part.Data, create);
        }
        return registry;
    }

    private sealed class Spy(IChip chip, string part, List<string> pulses) : IChip
    {
        public void OnPowerOn(IChipContext context) => chip.OnPowerOn(context);

        public void OnInputsChanged(IChipContext context) => chip.OnInputsChanged(context);

        public void OnScheduledEvent(IChipContext context, int eventId) => chip.OnScheduledEvent(context, eventId);

        public void OnControlChanged(IChipContext context, int control) => chip.OnControlChanged(context, control);

        public void OnSignal(IChipContext context, int probe, in SignalEdge edge) => chip.OnSignal(context, probe, in edge);

        public void OnFalsePulse(IChipContext context, int pin)
        {
            pulses.Add($"{part} pin {pin}");
            chip.OnFalsePulse(context, pin);
        }
    }
}
