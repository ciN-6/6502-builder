# RAM for the stack

Your program is right, and its `jsr` writes the return address into a stack that keeps nothing. Give the computer what
it lacks: a memory it can write to. You will seat a [RAM](part:core.as6c62256), wire it, and the program of the last
tech, unchanged, will at last show its message.

## Seat the RAM

1. Switch the workbench off. If the power stays on while you change the build, the old text stays on the LCD and you
   will not know whether the new wiring works.
2. Find room for the RAM across the groove of a breadboard, pin 1 bottom left like the other chips. It does not matter
   which board: if yours is full, add one, or free some room, by taking the LEDs off for instance.

```pinout core.as6c62256 highlight=14,20,22,27,28
```

3. Wire [VCC](pin:core.as6c62256/28) to a **+** rail and [VSS](pin:core.as6c62256/14) to a **−** rail. VSS is the
   ground: the RAM's sheet calls it that.

## Address and data

The RAM has the EEPROM's pins in the EEPROM's places, so you wire it the same way.

4. Wire the processor's A0–A14 to the RAM's A0–A14: [A0](pin:core.w65c02s/9) to [A0](pin:core.as6c62256/10), and so on
   up to [A14](pin:core.w65c02s/24) and [A14](pin:core.as6c62256/1). As on the EEPROM, the address pins are not in order
   along the chip: follow their names.
5. Wire D0–D7 to DQ0–DQ7: [D0](pin:core.w65c02s/33) to [DQ0](pin:core.as6c62256/11), up to
   [D7](pin:core.w65c02s/26) and [DQ7](pin:core.as6c62256/19).

## When does it answer?

The RAM must answer the addresses `$0000` to `$3FFF`, where the stack is, and keep quiet elsewhere. Its sixteenth
address line, A15, is not one of its pins: the other chips take care of it.

| Addresses | Who answers a read |
|---|---|
| `$0000`–`$3FFF` | The RAM, 16 KiB of its 32 |
| `$4000`–`$5FFF` | Nobody |
| `$6000`–`$7FFF` | The 65C22 |
| `$8000`–`$FFFF` | The EEPROM |

6. Wire [WE](pin:core.as6c62256/27) to the processor's [R/W](pin:core.w65c02s/34). The RAM writes when the processor
   writes, and reads when it reads. Do not tie it high, as you did on the ROM.
7. Wire [OE](pin:core.as6c62256/22) to the processor's [A14](pin:core.w65c02s/24). A14 is low from `$0000` to `$3FFF`:
   there the RAM's outputs are on, and above `$4000` they are off, so the RAM leaves the bus to the 65C22 and the EEPROM.

OE does not matter to a write, so a write at `$4000`–`$7FFF`, to the 65C22 included, goes into the upper half of the
RAM too, which nothing reads back.

## Wait for the clock

[CE](pin:core.as6c62256/20) tells the RAM it is chosen. It must be low when A15 is low, so that the RAM answers below
`$8000`, and only while the clock is high. The video calls this pin CS, for chip select. The sheet calls it CE, and so
does your EEPROM.

8. Find a free NAND gate. It is a third 74HC1G00, seated and powered like the others, or a free gate of the 74HC00 if
   you swapped to it: take off the wires that hold its inputs high first. Wire both of its inputs to different sources:
   A15 inverted, which is the line that already goes to the EEPROM's [CE](pin:core.at28c256/20), and the clock,
   the processor's [PHI2](pin:core.w65c02s/37).
9. Wire the gate's output to the RAM's CE.

The RAM is now chosen when A15 is low and the clock is high.

The clock is there for a reason that the game does not show you. The data sheet asks that the address stay still
while the RAM is written. A real processor changes its address as the clock moves, and a RAM chosen all the time
could write a stray byte on the way. With CE following the clock, the RAM is deaf while the address changes. The
game does not simulate this delay: its chips answer at once and the address changes in one step, so a RAM whose CE
is wired to A15 alone works too, and the tech can succeed that way. On a real board it may not.

## The same program

10. Switch on and reset, without touching the EEPROM. The program is the one from the last tech, unchanged. This time the
    message shows, one character after another, about 67 seconds after the reset at 10 Hz, against 45 before the
    subroutines: each of the 18 calls costs 12 cycles.

A faster clock is optional. The {core.clock-module.grade.fast.frequency} module of *Assembly* shows the message in a
second or two.

The tech has two goals. The **Subroutines** validation watches the Arduino Mega: a `jsr` writes its return address, and
an `rts` must read the same one back, 8 times. The **Whole message** validation reads the LCD, as in *Hello, world! on
two lines*. Each is met once and for all, and both are needed: the old program without `jsr` shows the message but
meets only one.

## Read the stack again

11. Put the clock module in **STEP**, reset, and step on to the first `rts`, at `$807C`. The Arduino shows the `jsr`
    and the `rts` as before. This time the RAM answers.

| Cycle | Address | Data | R/W | What happens |
|---|---|---|---|---|
| 1 | `$807C` | `$60` | r | The opcode of `rts` |
| 2 | `$807D` | `$8D` | r | The next byte, which it does not use |
| 3 | `$01FD` | — | r | An internal cycle, on the stack |
| 4 | `$01FE` | `$11` | r | The low byte of the return address |
| 5 | `$01FF` | `$80` | r | The high byte of the return address |
| 6 | `$8011` | `$80` | r | The last byte of the call, read again |

The `rts` finds what the `jsr` wrote: the return address `$8011`. It reads that byte again, adds 1, and the next cycle fetches the instruction at `$8012`.

## What the stack still allows

You have nothing to program here, only to know.

- A subroutine that changes A gives it back wrong to the code that called it. To keep A, start the subroutine with
  `pha`, which puts A on the stack, and end it with `pla`, which takes it back, just before `rts`.
- A `pha` with no `pla` leaves a byte on the stack: the `rts` reads it as part of the return address and the processor
  is lost.
- The stack is 256 bytes, so 128 nested calls: each takes two. A 129th call writes over the first return address, and
  the stack overwrites itself.
