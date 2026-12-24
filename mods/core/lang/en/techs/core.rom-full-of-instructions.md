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

The processor's A15 goes nowhere yet: whether it is 0 or 1, the EEPROM sees the same address.

## Fill it with NOPs

9. In the Editor, fill the whole image with `$EA`, then write it into the EEPROM with the
   [programmer](part:core.programmer): place the programmer beside the breadboard, drag the EEPROM from the breadboard
   onto it, open the programmer's face by its tab in the top drawer, press "Write from Editor", and drag the EEPROM
   back into its holes. Its bytes go with it. "Read chip → Editor" does the reverse, copying a chip's bytes into the Editor.

## Step through the reset

10. Hold reset, step through the reset sequence on the Arduino and let go.

At a reset the processor does not know where the program starts. It reads the start address from the same place every
time, fixed inside the chip: `$FFFC` and `$FFFD`. This is the reset vector: an address, not an instruction. It takes two
bytes because an address is 16 bits wide and the data bus only 8; the low byte comes first.

The EEPROM has only A0–A14, so it sees an address without its top bit, which is worth `$8000`. The Editor shows the
image by the EEPROM's addresses, which is why the vector sits at `$7FFC`.

A new image full of `$EA` gives the vector `$EAEA`, and the processor runs `NOP`s there, exactly as with the resistors,
except that now the bytes come from memory.

## Point the reset vector

11. In the Editor, put `$00` at `$7FFC` and `$80` at `$7FFD`, and write the chip again. The vector now reads `$8000`.

| The processor reads | The EEPROM sees | Byte | What it is |
|---|---|---|---|
| `$FFFC` | `$7FFC` | `$00` | low byte of the start address |
| `$FFFD` | `$7FFD` | `$80` | high byte of the start address |
| `$8000` | `$0000` | first byte of the image | first opcode of the program |

## A first program

12. Put five bytes at the start of the image, `$0000` onwards, and write the chip:

```
A9 42     ; LDA #$42  load $42 into the accumulator
8D 00 60  ; STA $6000 store it at $6000
```

The processor alone decides every address; the other chips only answer. It gets it from the reset sequence, from its
*program counter* or from the instruction it is running. The vector gives the program counter its first value; it then
moves up by one for each byte read, and a `JMP` gives it another. A *register* is a small cell inside a chip: the
program counter and the accumulator are two.

| Address | Who chose it | What happens |
|---|---|---|
| `$FFFC`, `$FFFD` | the reset sequence | reads `$00`, `$80` |
| `$8000`, `$8001` | the program counter | reads `A9 42` |
| `$8002`, `$8003`, `$8004` | the program counter | reads `8D 00 60` |
| `$6000` | the instruction, `STA $6000` | writes `$42` |
| `$8005` | the program counter | reads the next opcode |

R/W is an output of the processor that gives the direction of the data bus: at 1 it reads; at 0 it writes and supplies
the byte. Reading the program, operands included, is only reads: `LDA #$42` leaves R/W at 1. `STA` copies the
accumulator to an address: its first three cycles read `8D 00 60`, the fourth writes, and R/W is at 0 for that cycle
only.

Nothing is special about `$6000` to the processor. It is where the 65C22 will answer, added further on: its port B,
which will light the LEDs. It is below `$8000`, outside the range the EEPROM will keep. In `8D 00 60` it is written low
byte first, like the vector.

13. Reset and step. After the vector, the processor reads `$A9` at `$8000`, then `$42`; it reads `$8D 00 60`, then
    drives `$6000` on the address bus, pulls R/W low and puts `$42` on the data bus: the Arduino shows a `W` at
    `$6000`, but not necessarily `$42`. Some bits are wrong, and differ from one try to the next.

That is a short circuit. With CE tied low the EEPROM is always selected and ignores R/W: it puts its `$EA` on the data
bus while the processor puts `$42` there. Where the two bytes differ, one chip pulls the line to 1 and the other to 0,
and the Arduino reads anything. The cure is for the EEPROM to keep quiet when the address is not for it. A15 is 1 for
the program and 0 at `$6000`.

The pins in conflict flash red. A short circuit that is over in a blink, like this one, harms nothing. A chip whose
conflict lasts heats up, turns red, cracks, makes errors, then burns out; the damage is permanent.

## Decode the address

A15 is the top bit of the address. Nobody flips it: it follows the address. This one wire cuts the addresses in two
halves: the upper one for the EEPROM, with the program and the vector, the lower one for the other chips.

| Address | In binary | A15 | CE (A15 inverted) | EEPROM |
|---|---|---|---|---|
| `$8000` | `1000 0000 0000 0000` | 1 | 0 | answers |
| `$FFFC` | `1111 1111 1111 1100` | 1 | 0 | answers |
| `$6000` | `0110 0000 0000 0000` | 0 | 1 | silent |

The EEPROM must answer when A15 is 1, but CE selects it at 0: wired straight, A15 would do the opposite. A gate turns
it over. A [74HC1G00](part:core.74hc1g00) is a single NAND gate. A NAND's output is 0 only when both its inputs are 1:

| A | B | Y |
|---|---|---|
| 0 | 0 | 1 |
| 0 | 1 | 1 |
| 1 | 0 | 1 |
| 1 | 1 | 0 |

With its two inputs tied together, only the first and the last row count: 0 in, 1 out; 1 in, 0 out. It is an inverter.

```pinout core.74hc1g00 highlight=1,2,3,4,5,6
```

The chip has six pins: three for the gate ([A](pin:core.74hc1g00/2), [B](pin:core.74hc1g00/1) and
[Y](pin:core.74hc1g00/4)), two for the power, and [NC](pin:core.74hc1g00/5), joined to nothing.

14. Seat the 74HC1G00 across the groove, pin 1 bottom left, and wire [VCC](pin:core.74hc1g00/6) to a **+** rail and
    [GND](pin:core.74hc1g00/3) to a **−** rail.
15. Wire the processor's [A15](pin:core.w65c02s/25) to both inputs of the gate, A and B.
16. Pull out the wire that ties the EEPROM's [CE](pin:core.at28c256/20) low, and wire CE to the gate's output,
    Y, instead.

Now the address asked decides whether the EEPROM answers. The bytes you wrote stay where they were: A15 chooses the
chip, not the byte inside it.

17. Reset and step through the first program again. This time the Arduino shows a clean `$42` written at `$6000`: the
    EEPROM keeps quiet, so nothing fights the processor on the data bus. Nothing answers at `$6000` yet; the next chip
    will.

## Add the interface adapter

A [65C22](part:core.w65c22) is a *versatile interface adapter*, a VIA: two 8-bit ports, port A and port B, whose lines
the processor sets as inputs or outputs and reads or writes as if they were memory.

```pinout core.w65c22 highlight=1,20,22,23,24,25,34,35,36,37,38
```

18. Seat the 65C22 on the new breadboard, across its groove, pin 1 bottom left. Wire [VDD](pin:core.w65c22/20) to a
    **+** rail and [VSS](pin:core.w65c22/1) to a **−** rail, and join that board's rails to the first board's.

## Decode its address

The 65C22 must answer from `$6000` to `$7FFF` and nowhere else, because other chips will take `$4000`–`$5FFF`. It is
selected when [CS1](pin:core.w65c22/24) is 1 **and** [CS2B](pin:core.w65c22/23) is 0. You have the address lines, A15
already inverted, and a second 74HC1G00. Look at which address bits tell the addresses apart:

| Address | A15 | A14 | A13 | The 65C22 answers |
|---|---|---|---|---|
| `$0000` | 0 | 0 | 0 | no |
| `$2000` | 0 | 0 | 1 | no |
| `$4000` | 0 | 1 | 0 | no |
| `$6000` | 0 | 1 | 1 | yes |
| `$7FFF` | 0 | 1 | 1 | yes |
| `$8000` | 1 | 0 | 0 | no |

19. Wire it. To check, step through each write to `$6000` and `$6002` on the Arduino, then watch the LEDs light. If
    you are stuck, the Hints help.

## Bus and control

20. Wire the VIA's [R/WB](pin:core.w65c22/22) to the processor's [R/WB](pin:core.w65c02s/34),
    [PHI2](pin:core.w65c22/25) to the clock, [RESB](pin:core.w65c22/34) to the reset line, and
    [D0](pin:core.w65c22/33)–[D7](pin:core.w65c22/26) to the data bus. When the processor reads it, the VIA drives the
    data bus while the clock is high; when the processor writes, the VIA takes the byte as the clock falls.

## Select its registers

The 65C22 has registers too: 16 cells of one byte. The processor writes and reads them as it does memory, but they
command the pins of the chip. The top of the address picks the chip, the bottom picks the register.

21. Wire the processor's A0–A3 to [RS0](pin:core.w65c22/38)–[RS3](pin:core.w65c22/35). They give a number from 0 to
    15:

| Address | A3 A2 A1 A0 | Register | What it does |
|---|---|---|---|
| `$6000` | 0 0 0 0 | ORB / IRB | Port B: written, the levels of its output lines; read, the levels on its lines |
| `$6001` | 0 0 0 1 | ORA / IRA | Port A, the same |
| `$6002` | 0 0 1 0 | DDRB | Port B's directions: a bit at 1 makes its line an output, at 0 an input |
| `$6003` | 0 0 1 1 | DDRA | Port A's directions |

Each port has two registers: DDRB says the direction of each line, ORB the level of those that are outputs. One bit per
line, bit 0 for PB0. After a reset everything is an input: `$FF` at `$6002` comes before `$55` at `$6000`. Store `$FF`
at `$6002` and port B becomes eight outputs; store `$55` at `$6000` and [PB0](pin:core.w65c22/10)–[PB7](pin:core.w65c22/17)
carry `01010101`, PB0 first at 1.

The register's number comes from the chip; where it starts, `$6000`, comes from the wiring. A4 to A12 do not go to the
65C22, so `$6010` reaches the same register as `$6000`. This tech uses only `$6000` and `$6002`; port A is the same in
one sentence, and the 65C22's Datasheet lists them all. Its timers, shift register and interrupts wait for later techs.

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

## Fewer chips

A [74HC00](part:core.74hc00) holds four of those NAND gates in one chip, with a single power supply and less room on the
breadboard. Swapping your two 74HC1G00s for one is optional.

```pinout core.74hc00 highlight=7,14
```

25. Seat the 74HC00 across the groove, pin 1 bottom left, and wire [VCC](pin:core.74hc00/14) to a **+** rail and
    [GND](pin:core.74hc00/7) to a **−** rail. Move the two gates' wiring onto two of its gates. Tie the inputs of the
    gates you do not use high: a floating input picks up noise.
