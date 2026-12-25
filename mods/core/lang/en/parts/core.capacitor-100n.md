# 0.1 µF capacitor

A small ceramic disc on two legs, marked 104. It holds a little charge and gives it back at once, which is what a chip
needs when many of its outputs switch together. It has no polarity: either leg can go to plus.

## Ground bounce

When eight outputs of one chip go from 0 to 1 at the same instant, such as port B of a [65C22](part:core.w65c22) going
from `$00` to `$FF`, the chip draws a sudden current through its own supply legs and wires. Its ground jumps for an
instant, and every output it should hold at 0 jumps with it. An input that acts on an edge, such as the E of an LCD or
the PHI2 of a processor, takes that spike for a pulse.

Fewer than eight outputs going up together never do it.

## Where to put it

- One leg on a **+** rail, the other on a **−** rail.
- At most **5 cm**, 20 holes, from the chip, measured from its nearest leg to the chip's nearest pin.

It protects every chip within that distance. Farther away, or on anything but plus and minus, it does nothing.

| Distance from the chip | Spike left on an output held at 0 |
|---|---|
| no capacitor | about 1.9 V: a false pulse |
| 0 mm | about 0.4 V |
| 10 mm | about 0.55 V |
| 25 mm | about 0.8 V |
| 50 mm | about 1.1 V |

The spike that is left is too small to act, and an [oscilloscope](part:core.oscilloscope) still shows it. How high it
jumps varies from one board to another: on many it is smaller and passes unnoticed.
