# Arduino Mega

An instrument for the workbench, not a part of your computer: an Arduino Mega running one fixed sketch, the **bus
monitor**. It costs {core.arduino-mega.price}. It watches the buses of your build and prints one line per clock pulse, so
you can see what the processor does cycle by cycle.

It is powered by its USB cable as soon as the workbench is on. Its pins are inputs: it only listens, it drives
nothing.

## What it reads

At each rising edge of the clock on [pin 2](pin:core.arduino-mega/2), the sketch reads:

| Signal | Pins | Order |
|---|---|---|
| Clock | [2](pin:core.arduino-mega/2) | Where the reading starts |
| R/W | [3](pin:core.arduino-mega/3) | 1 for a read, 0 for a write |
| Address, 16 lines | The even pins 22 to 52 | A15 on pin 22, down to A0 on pin 52 |
| Data, 8 lines | The odd pins 39 to 53 | D7 on pin 39, down to D0 on pin 53 |

Each cycle gives one line: the address, the data, and `r` for a read or `W` for a write. The last 64 cycles are kept.

## Ground

One of its [GND](pin:core.arduino-mega/74) pins must go to the ground rail of your build. Without it the Arduino has
nothing to measure your levels against: every line it reads is noise, though the clock still arrives. A line you did not
wire reads noise too.

The other pins are drawn, but do nothing in this version.
