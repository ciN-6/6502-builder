using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core.Cpu;
using RetroComputer.Mods.Core.Tests.Cpu;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>
/// The processor running the program of <em>Hello, world</em>, the 65C22 on its bus at <c>$4000</c> and the LCD on the
/// 65C22's ports: port B on DB0–DB7, PA5 on RS, PA6 on R/W and PA7 on E, with no view and no breadboard.
/// </summary>
public sealed class Lcd8x1IntegrationTests
{
    private const string Program = """
          .org $8000
        reset:
          ldx #$ff
          txs
          lda #$ff
          sta $4002        ; DDRB: port B out
          lda #$e0
          sta $4003        ; DDRA: PA5-PA7 out
          lda #0
          sta $4001
          ldy #$30         ; 40 ms and more before the first instruction
        power:
          jsr delay
          dey
          bne power
          lda #$30         ; function set, 8 bits, one line
          jsr command
          lda #$0e         ; display on, cursor on
          jsr command
          lda #$06         ; entry mode, increment
          jsr command
          lda #$01         ; clear
          jsr command
          jsr delay        ; clear takes 1.52 ms
          lda #'H'
          jsr character
        done:
          jmp done
        command:
          sta $4000
          lda #$00
          sta $4001
          lda #$80
          sta $4001
          lda #$00
          sta $4001
          jmp delay
        character:
          sta $4000
          lda #$20
          sta $4001
          lda #$a0
          sta $4001
          lda #$20
          sta $4001
        delay:
          ldx #$ff
        wait:
          dex
          bne wait
          rts
        """;

    [Fact]
    public void The_processor_the_65C22_and_the_LCD_show_H_and_a_reset_leaves_the_text()
    {
        var cpu = new CpuOnBench();
        var bench = cpu.Bench;

        var via = bench.Place(W65C22.Data, new W65C22());
        for (var bit = 0; bit < 8; bit++)
            bench.Connect(via, W65C22.DataPins[bit], cpu.Net("D" + bit));
        for (var bit = 0; bit < 4; bit++)
            bench.Connect(via, W65C22.RegisterSelectPins[bit], cpu.Net("A" + bit));
        bench.Connect(via, W65C22.Rwb, cpu.Net("RWB"));
        bench.Connect(via, W65C22.Phi2, cpu.Net("PHI2"));
        bench.Connect(via, W65C22.Resb, cpu.Net("RESB"));
        bench.Connect(via, W65C22.Cs1, cpu.Net("A14"));
        bench.Connect(via, W65C22.Cs2b, cpu.Net("A15"));

        var lcd = bench.Place(Lcd8x1.Data, new Lcd8x1());
        for (var bit = 0; bit < 8; bit++)
        {
            var net = bench.AddNet();
            bench.Connect(via, W65C22.PortBPins[bit], net);
            bench.Connect(lcd, St7066U.Db0 + bit, net);
        }
        foreach (var (portBit, pin) in new[] { (5, St7066U.Rs), (6, St7066U.ReadWrite), (7, St7066U.Enable) })
        {
            var net = bench.AddNet();
            bench.Connect(via, W65C22.PortAPins[portBit], net);
            bench.Connect(lcd, pin, net);
        }

        var result = W65C02S.Assembler.Assemble(Program);
        Assert.Empty(result.Errors);
        result.Bytes.ToArray().CopyTo(cpu.Memory, result.Origin);
        cpu.Memory[0xFFFC] = 0x00;
        cpu.Memory[0xFFFD] = 0x80;

        cpu.PowerOn();
        cpu.Reset();
        for (var cycle = 0; cycle < 120_000; cycle++)
        {
            cpu.Cycle();
            bench.Advance(1000);
        }

        var reading = bench.Reading(lcd);
        Assert.Equal('H', reading[0]);
        Assert.Equal(' ', reading[1]);
        Assert.Equal(1, reading[Lcd8x1.Reading.Offset("on")]);

        // The processor and the 65C22 reset: the 65C22 lets go of the LCD's lines, which hold their levels, and the text stays.
        cpu.Drive("RESB", NetValue.Strong0);
        for (var cycle = 0; cycle < 4; cycle++)
        {
            cpu.Cycle();
            bench.Advance(1000);
        }
        Assert.Equal('H', bench.Reading(lcd)[0]);
        Assert.Equal(1, bench.Reading(lcd)[Lcd8x1.Reading.Offset("on")]);
    }
}
