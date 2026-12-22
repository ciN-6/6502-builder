# Hello, world! on two lines

The [8×2 LCD](part:core.lcd-8x2) has two rows of 8 cells: `Hello, ` fits on the first, `world!` on the second, and nothing
has to scroll any more. It has the same controller as the [8×1](part:core.lcd-8x1), and one thing more: a light behind the
glass.

You need the 8×2 LCD, a [15 Ω resistor](part:core.resistor-15) and 2 more wires. The potentiometer and the wires of the 8×1
serve again.

## Change the screen

1. Switch the workbench off. Remove the fourteen wires that reach the 8×1, then the 8×1 itself: they go back to the
   Inventory. Leave the [potentiometer](part:core.potentiometer-10k) where it is, with its wire to ground.
2. Lay the 8×2 in its place. The fourteen pins of its connector have the same roles, in the same order, from pin 1 at the
   top left. Draw the same wires again:

| LCD | Pin | Goes to |
|---|---|---|
| [VSS](pin:core.lcd-8x2/1) | 1 | A **−** rail |
| [VDD](pin:core.lcd-8x2/2) | 2 | A **+** rail |
| [V0](pin:core.lcd-8x2/3) | 3 | [Pin 2](pin:core.potentiometer-10k/2) of the potentiometer |
| [RS](pin:core.lcd-8x2/4) | 4 | [PA5](pin:core.w65c22/7) |
| [R/W](pin:core.lcd-8x2/5) | 5 | [PA6](pin:core.w65c22/8) |
| [E](pin:core.lcd-8x2/6) | 6 | [PA7](pin:core.w65c22/9) |
| [DB0](pin:core.lcd-8x2/7) to [DB7](pin:core.lcd-8x2/14) | 7 to 14 | [PB0](pin:core.w65c22/10) to [PB7](pin:core.w65c22/17) |

## Wire the backlight

The light has two pads of its own at the right edge of the board: the current comes in at [A](pin:core.lcd-8x2/15) and goes
out at [K](pin:core.lcd-8x2/16). Like an LED, it needs a resistor in series, and the board has none. Through 15 Ω, about
60 mA flow, which is what it wants. Straight between the rails it would take 240 mA and burn out in less than a second.

3. Keep the power off until this is done. Plant the 15 Ω resistor with one lead in a **+** rail and the other in a free
   strip. Wire that strip to A, and K to a **−** rail.

## Run the old program

4. Switch the workbench on and reset, without touching the EEPROM. The glass lights up, and about 45 seconds later the
   message starts to scroll, as it did on the 8×1: on the first row only, the second stays empty.

This checks the wiring before you change the code. If the screen is hard to read, turn the potentiometer as you did for the
8×1.

## Ask for two lines

The second row is empty because *function set* asked for one line. Bit 3 says how many: 1 for two lines.

5. In the first instruction your program sends, change the first line to this one:

```asm
  lda #%00111000  ; function set: 8 bits, two lines
```

## Go to the second line

The LCD's memory is now two lines of 40 characters. The first row shows the start of the first line, the second row the start
of the second. After `Hello, ` the cursor is still on the first line: `world!` would be written there, and only its `w` would
fit on the screen.

6. Between the block that sends `" "` and the one that sends `"w"`, send this instruction:

```asm
  lda #%11000000  ; go to the start of the second line
  sta PORTB
  lda #0          ; an instruction
  sta PORTA
  lda #E
  sta PORTA
  lda #0
  sta PORTA
```

Its first 1 names the instruction, which moves the cursor to an address; the seven bits after it are the address. The second
line starts at `$40`, which is `%1000000`.

## Stop the scrolling

The message fits: it must stay still.

7. At the end of the program, remove the scrolling, from `lda #%00011000` to `jmp scroll`, and put the loop in place back:

```asm
loop:
  jmp loop
```

8. Assemble, write the EEPROM, put it back and reset. The **Whole message** validation counts each character that shows in
   its place, 12 in all, as spaces do not count. The tech succeeds when the `!` appears, about 45 seconds after the reset at
   {core.clock-module.grade.slow.frequency}.

## Thirteen times the same block

Read your program again. Thirteen blocks send the thirteen characters, and from one to the next a single line changes. A
*subroutine* would hold that block once, and the program would call it for each character.

But when a subroutine ends, the processor has to go back to where it was called from, so it must have written that address
down somewhere. The EEPROM cannot take it, since the processor only reads from it. It needs memory it can write to, **RAM**,
and this computer has none yet.
