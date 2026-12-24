# Quiet power

Make the screen show a full block in front of your message: `█Hello, ` on the first line, `world!` on the second. The
block is the byte `$FF`, sent to the LCD like a letter. Your computer will lose it. You will catch the cause on an
[oscilloscope](part:core.oscilloscope) and cure it with a [0.1 µF capacitor](part:core.capacitor-100n).

Both are now on sale. The clock module and the rest of the build stay as they are.

## Set up the oscilloscope

1. Switch the workbench off. Buy the oscilloscope and put it beside the breadboards.
2. Drag the tip of **CH1** to a free hole in the column of [PA7](pin:core.w65c22/9), whose wire goes to
   [E](pin:core.lcd-8x2/6) of the LCD. Drag its ground to the **−** rail just below, a few holes away.
3. Drag the tip of **CH2** to a free hole in the column of [PB7](pin:core.w65c22/17), and its ground to the **−** rail
   too, close by. A ground more than 2 cm from its tip draws ripple your build does not have.

E is what you want to watch. PB7 tells the oscilloscope when to look: every character of `Hello` leaves it at 0, and the
block is the first byte that raises it.

## Send the block

4. In your program, find the two lines that clear the display, `lda #%00000001` and `jsr lcd_instruction`, and add these
   lines right after them:

```asm
  lda #$00
  sta PORTB
  lda #$ff
  jsr print_char
```

**Do not skip the first two lines.** Port B must be at `$00` when `$FF` arrives. The clear instruction leaves `$01` on
it: going from there straight to `$FF` raises seven outputs, not eight, and nothing goes wrong. You would see the block
and learn nothing of what can take it away.

5. Assemble, write the EEPROM, put it back, switch on and reset.

## Watch it disappear

6. Watch the screen. About 24 seconds after the reset at 10 Hz, `H` lands in the first cell, where the block should be.
   The message goes on as before, and the block is nowhere. The **Whole message** validation does not move.

The program is right: it sends `$FF` first. Something between the 65C22 and the LCD did more than the program asked.

## Catch the pulse

7. On the front of the oscilloscope or in its tab, set the time base to 10 ns a division, CH1 to 1 V a division, the
   trigger's source to CH2 and its mode to **Single**. The front names these **TIME/DIV**, **CH1 /DIV**, **SOURCE** and
   **TRIGGER**. Leave the slope on **Rising**.
8. Press the reset button, release it, then press **ARM**. The oscilloscope now waits for PB7 to rise, about 19 seconds
   later, and keeps that one picture.

CH2 climbs from 0 to 5 V: port B going to `$FF`. CH1 shows a sharp spike of about 1.7 V on E, which the program holds at
0 at that moment.

That is **ground bounce**. Eight outputs of the 65C22 went from 0 to 1 at the same instant. The chip drew a sudden current
through its own supply legs and wires, its ground jumped, and every output it held at 0 jumped with it. The LCD acts on
the edges of E, so it took the spike for a pulse. RS was at 0: it read `$FF` as an instruction, one that moves its cursor
to a place where no cell is. The block the program then sent went there.

## Put a capacitor beside the chip

9. Switch off. Buy a capacitor and plant it with one leg in the **+** rail and the other in the **−** rail beside it, on the
   breadboard of the [65C22](part:core.w65c22) and level with that chip. It has no polarity: either leg can go to plus.

```pinout core.capacitor-100n highlight=1,2
```

10. Switch on and reset. About 20 seconds later the block lights up in the first cell, and `Hello, ` follows it. The
    whole message is there about 71 seconds after the reset, block included: that is what the **Whole message** validation
    asks for.

The capacitor holds a little charge right beside the chip and gives it at once when the outputs switch, so the current no
longer comes all the way through the wires. Arm the oscilloscope again as in step 8: the spike is still there, much smaller,
too small to act.

It must be close: at most 5 cm from the chip, 20 holes, measured from its nearest leg to the chip's nearest pin. Farther
away, or on anything but plus and minus, it does nothing.

## A good habit

On many breadboards this jump is smaller and passes unnoticed, until the day a longer program or one more wire makes it
big enough. Put a capacitor beside **each** chip, between its plus and minus: it costs next to nothing, and the fault it
prevents is one of the hardest to find.
