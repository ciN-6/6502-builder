# A ROM full of instructions

Hard-wiring `$EA` onto the data bus gave the processor one instruction to run, forever. To give it a program, it
needs memory it can read: a [28C256](part:core.at28c256), an EEPROM holding 32,768 bytes. Its bytes stay in it with
the power off, and they go with the chip wherever you put it. A new one is erased: every byte reads `$FF`.

## Pull out the NOP

1. Remove the eight [1 kΩ resistors](part:core.resistor-1k) from the data bus. From now on the EEPROM drives it.

## Seat the EEPROM

```pinout core.at28c256 highlight=14,20,22,27,28
```

2. Seat the 28C256 across the groove of the breadboard, pin 1 bottom left, like the processor.
3. Wire [VCC](pin:core.at28c256/28) to a **+** rail and [GND](pin:core.at28c256/14) to a **−** rail.
4. Tie [WE](pin:core.at28c256/27) high: the processor will only read this chip, never write it.
5. Tie [OE](pin:core.at28c256/22) low, so its outputs are on whenever the chip is selected.
6. For now, tie [CE](pin:core.at28c256/20) low too. The chip is then always selected: it answers at every address.

CE, OE and WE are *active low*: each does its job at 0. Read with CE and OE low and WE high, the chip puts the byte
at the address on A0–A14 onto I/O0–I/O7; otherwise it lets go of the data bus.

## Address and data

7. Wire the processor's A0–A14 to the EEPROM's A0–A14: [A0](pin:core.w65c02s/9) to [A0](pin:core.at28c256/10),
   and so on up to [A14](pin:core.w65c02s/24) and [A14](pin:core.at28c256/1). The EEPROM's address pins are not
   in order along the chip: follow their names, not their places.
8. Wire D0–D7 to I/O0–I/O7: [D0](pin:core.w65c02s/33) to [I/O0](pin:core.at28c256/11), up to
   [D7](pin:core.w65c02s/26) and [I/O7](pin:core.at28c256/19).

The processor's A15 goes nowhere yet: whether it is 0 or 1, the EEPROM sees the same address. `$FFFC` reaches it as
`$7FFC`.

## Fill it with NOPs

9. In the Editor, fill the whole image with `$EA`, then write it into the EEPROM with the
   [programmer](part:core.programmer): place the programmer beside the breadboard, drag the EEPROM from the breadboard
   onto it, open the programmer's face by its tab in the top drawer, press "Write from Editor", and drag the EEPROM
   back into its holes. Its bytes go with it. "Read chip → Editor" does the reverse, copying a chip's bytes into the Editor.

## Step through the reset

10. Hold reset, step through the reset sequence on the Arduino and let go. The processor reads its reset vector at
    `$FFFC` and `$FFFD`, which the EEPROM sees as `$7FFC` and `$7FFD`: `$EA` and `$EA`. It jumps to `$EAEA` and runs
    `NOP`s, exactly as with the resistors, except that now the bytes come from memory.

## Point the reset vector

11. In the Editor, put `$00` at `$7FFC` and `$80` at `$7FFD`, and write the chip again. The 6502 reads an address
    low byte first, so the vector now reads `$8000`, and `$8000` reaches the EEPROM as `$0000`, its first byte.

## A first program

12. Put five bytes at the start of the image, `$0000` onwards, and write the chip:

```
A9 42     ; LDA #$42  load $42 into the accumulator
8D 00 60  ; STA $6000 store it at $6000
```

13. Reset and step. After the vector, the processor reads `$A9` at `$8000`, then `$42`; it reads `$8D 00 60`, then
    drives `$6000` on the address bus, pulls R/W low and puts `$42` on the data bus: the Arduino shows a `W`.

With CE tied low the EEPROM answers at `$6000` too, so during that write it drives the data bus against the
processor, and the workbench reports a short circuit. Selecting the chip only for `$8000`–`$FFFF`, where A15 is 1,
takes a gate.

## Decode the address

A [74HC00](part:core.74hc00) holds four NAND gates. A NAND's output is 0 only when both its inputs are 1:

| A | B | Y |
|---|---|---|
| 0 | 0 | 1 |
| 0 | 1 | 1 |
| 1 | 0 | 1 |
| 1 | 1 | 0 |

With its two inputs tied together, a NAND is an inverter: 1 in, 0 out.

```pinout core.74hc00 highlight=7,11,12,13,14
```

14. Seat the 74HC00 across the groove, pin 1 bottom left, and wire [VCC](pin:core.74hc00/14) to a **+** rail and
    [GND](pin:core.74hc00/7) to a **−** rail.
15. Wire the processor's [A15](pin:core.w65c02s/25) to both inputs of the fourth gate,
    [4A](pin:core.74hc00/12) and [4B](pin:core.74hc00/13).
16. Pull out the wire that ties the EEPROM's [CE](pin:core.at28c256/20) low, and wire CE to the gate's output,
    [4Y](pin:core.74hc00/11) instead.

Now CE is A15 inverted. From `$8000` to `$FFFF` A15 is 1, CE is 0 and the EEPROM answers; from `$0000` to `$7FFF`
A15 is 0, CE is 1 and it lets go of the data bus. Reading `$0000` finds nothing there: the data bus floats. The
EEPROM still sees `$8000` as `$0000` and `$FFFC` as `$7FFC`, so the bytes you wrote stay where they were.

17. Reset and step through the first program again. The write of `$42` to `$6000` meets no EEPROM on the bus: the
    short circuit is gone. Nothing answers at `$6000` yet; the next chip will.

## Add the interface adapter

A [65C22](part:core.w65c22) is a *versatile interface adapter*, a VIA: two 8-bit ports, port A and port B, whose lines
the processor sets as inputs or outputs and reads or writes as if they were memory.

```pinout core.w65c22 highlight=1,20,22,23,24,25,34,35,36,37,38
```

18. Seat the 65C22 on the new breadboard, across its groove, pin 1 bottom left. Wire [VDD](pin:core.w65c22/20) to a
    **+** rail and [VSS](pin:core.w65c22/1) to a **−** rail, and join that board's rails to the first board's.

## Decode its address

The VIA is selected when [CS1](pin:core.w65c22/24) is 1 and [CS2B](pin:core.w65c22/23) is 0. It should answer from
`$6000` to `$7FFF`: there A15 is 0, A14 is 1 and A13 is 1.

19. Use the 74HC00's third gate. Wire A15 inverted, the fourth gate's output [4Y](pin:core.74hc00/11), to
    [3A](pin:core.74hc00/9), and the processor's [A14](pin:core.w65c02s/24) to [3B](pin:core.74hc00/10). Wire the
    gate's output [3Y](pin:core.74hc00/8) to CS2B: it is 0 only when A15 is 0 and A14 is 1. Then wire the processor's
    [A13](pin:core.w65c02s/23) straight to CS1.

## Bus and control

20. Wire the VIA's [R/WB](pin:core.w65c22/22) to the processor's [R/WB](pin:core.w65c02s/34),
    [PHI2](pin:core.w65c22/25) to the clock, [RESB](pin:core.w65c22/34) to the reset line, and
    [D0](pin:core.w65c22/33)–[D7](pin:core.w65c22/26) to the data bus. When the processor reads it, the VIA drives the
    data bus while the clock is high; when the processor writes, the VIA takes the byte as the clock falls.

## Select its registers

21. Wire the processor's A0–A3 to [RS0](pin:core.w65c22/38)–[RS3](pin:core.w65c22/35). They pick one of the VIA's
    registers:

| Address | Register | What it does |
|---|---|---|
| `$6000` | ORB / IRB | Port B: written, the levels of its output lines; read, the levels on its lines |
| `$6001` | ORA / IRA | Port A, the same |
| `$6002` | DDRB | Port B's directions: a bit at 1 makes its line an output, at 0 an input |
| `$6003` | DDRA | Port A's directions |

After a reset DDRB and DDRA are 0: every line is an input and drives nothing. Store `$FF` at `$6002` and port B becomes
eight outputs; store `$55` at `$6000` and [PB0](pin:core.w65c22/10)–[PB7](pin:core.w65c22/17) carry `01010101`,
PB0 first at 1. The VIA's other registers, timers, shift register and interrupts, wait for later techs.

## Light up port B

An [LED](part:core.led) lights when a current runs through it, from its anode, the longer lead, to its cathode, on the
flat side of its dome. A [220 Ω resistor](part:core.resistor-220) in series keeps the current through it low enough.

22. Plant eight LEDs on the VIA's breadboard, one for each line of port B, [PB0](pin:core.w65c22/10) to
    [PB7](pin:core.w65c22/17): wire each line to an LED's anode, then plant a 220 Ω resistor from its cathode to a
    **−** rail. Keep them in a row along the board, PB0 at one end and PB7 at the other.

## Make them blink

23. Write the program at the start of the image, with `$00 $80` still at `$7FFC`:

```
A9 FF        LDA #$FF
8D 02 60     STA $6002   ; port B: eight outputs
A9 55        LDA #$55    ; $8005
8D 00 60     STA $6000
A9 AA        LDA #$AA
8D 00 60     STA $6000
4C 05 80     JMP $8005
```

`4C 05 80` jumps back to `$8005`, the second `LDA`: the bytes of an address go low byte first, as in the reset vector.
Setting the port's directions once is enough, so the loop leaves it out.

24. Write the image to the EEPROM, put it back, reset and run. The LEDs alternate: `01010101`, then `10101010`, every
    other LED lit in turn. Step the clock with the Arduino watching to see each write: `$FF` to `$6002`, then `$55` and
    `$AA` to `$6000`, again and again.
