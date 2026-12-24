# A clean 1 MHz clock

Run your computer at 1 MHz from a clock with sharp edges: a rise of a few nanoseconds, and a high state that stays high. A
[1 MHz crystal oscillator](part:core.crystal-oscillator-1mhz) gives it. You will look at it on the
[oscilloscope](part:core.oscilloscope), then spoil it on purpose with a wire that is too long, to know this fault the day it
comes by itself. The oscillator is now on sale.

The tech has two goals, in either order: the **Clean clock** validation and the **Ringing clock** validation. Each reads the
oscilloscope's probe on [PHI2](pin:core.w65c02s/37), for 1,000 periods at 1 MHz, and fills by itself.

## Put the probe on the clock

1. The tip of **CH1** goes to the column of [PHI2](pin:core.w65c02s/37), on the processor's breadboard. If that column has no
   free hole left, make room: drag the end of the wire that goes from there to pin 2 of the Arduino to a free hole in the
   column of [PHI2](pin:core.w65c22/25) of the 65C22. It is the same signal.
2. Drag the tip of **CH1** to the freed hole, and its ground to the **−** rail just above, a few holes away. More than 2 cm
   from the tip, the ground distorts the measure and neither validation reads it.

## Look at the edges of the clock module

3. On the front of the oscilloscope or in its tab, set the trigger's source to CH1, the time base to 50 ns a division, CH1 to
   2 V a division and the trigger mode to **Normal**. With the power on, each rising edge of the clock redraws the screen.

The trace climbs from 0 to 5 V on a slope. The **rise** measure of CH1 reads about 100 ns, and the frequency is the one you set
on the module.

## Put the oscillator in

4. Switch off. Remove the [clock module](part:core.clock-module) and its three wires.
5. Buy the oscillator. Put it across the groove of the processor's breadboard, on seven free columns, pin 1 at the bottom
   left.

```pinout core.crystal-oscillator-1mhz highlight=7,8,14
```

6. Wire [VCC](pin:core.crystal-oscillator-1mhz/14) to a **+** rail, [GND](pin:core.crystal-oscillator-1mhz/7) to a **−** rail,
   and [OUT](pin:core.crystal-oscillator-1mhz/8) to the hole the module's wire left in the column of PHI2. This clock wire must
   be short: straight, and under 10 cm.

## Measure at 1 MHz

7. Switch on and reset. Set the time base to 200 ns a division: two periods fit on the screen, and the frequency of CH1 is
   1 MHz.
8. Go to 5 ns a division. The rise is about 4 ns, twenty-five times sharper than the module's. The oscillator takes 3; a
   100 MHz oscilloscope cannot show an edge that sharp as it is, and stretches it a little.

The tip is at the processor and the ground close by: what you see is what the processor receives. The high state stays at 5 V,
and the **Clean clock** validation is filled.

## The Arduino cannot keep up

The Arduino takes 100 µs to read a cycle. At 1 MHz, a hundred go by in that time: the Arduino reads one in a hundred, and the
**Console** says, between two lines, how many were missed. Each line is still right.

After the reset, the program is soon at its end. The Console shows only the three addresses of its last instruction,
`loop: jmp loop`, coming back again and again, one of them with the data `4c`. That is the sign the processor is running well.

## Make the wire ring

9. With the power on, click the clock wire, the one that leaves OUT, then drag its middle far from the breadboard, about one
   breadboard length: the wire is then more than 25 cm long. The detour in the middle of a wire changes nothing to what it
   connects.
10. Set the time base to 10 ns a division. After each rise, the voltage goes past 5 V and falls back. In the oscilloscope's
    tab, the **dip after the edge** measure goes under 4.75 V: the **Ringing clock** validation is filled.
11. Reset and watch the Console: it shows other addresses, far from those of the loop, and does not come back to it. Pins may
    flash red: the lost processor and the other chips are fighting over the bus.

The wire **rings**: the edge reaches the end, travels back, comes again, and the voltage swings before it settles. When it
falls low enough and rises again, the processor counts one more clock edge. It moves on by a cycle the memory never saw, and
is lost.

## Shorten it

12. Shift and right-click the round handle in the middle of the wire: the wire is straight again. Reset: the Console is back
    to the three addresses of the loop.

Keep the clock wire short. The rule holds for any signal with sharp edges.

## Why a sharp edge is hard

Nothing to do here, only to know.

- A 1 MHz square wave is not made of 1 MHz alone. It is a sum of sine waves, its **harmonics**: 1 MHz, then 3, 5, 7 MHz and so
  on. The sharper the edge, the higher they go: edges of a few nanoseconds have some beyond 100 MHz.
- A breadboard does not treat them all alike. Its rows of metal side by side and its wires **attenuate** the highest ones and
  delay them: they shift in **phase**. What arrives no longer has the shape of what left.
- A good breadboard grips the wires harder. The contact is firmer, and a wire does not move when you work beside it.

## The blank screen

The LCD stays blank. The program is the same as before, so is the LCD, and the processor is running well. The processor now
sends its instructions one after another within microseconds: does the LCD have time to carry them out? The next tech answers
that.
