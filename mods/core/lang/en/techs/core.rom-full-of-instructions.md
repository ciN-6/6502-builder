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
   onto it, click it to open its face, press "Write from Editor", and drag the EEPROM back into its holes. Its
   bytes go with it. "Read chip → Editor" does the reverse, copying a chip's bytes into the Editor.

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
takes a gate: it is the next step.
