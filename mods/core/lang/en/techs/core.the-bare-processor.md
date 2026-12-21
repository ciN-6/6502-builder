# The bare processor

A computer starts with its processor. Yours is a [W65C02S](part:core.w65c02s), a modern member of the 6502
family, the processors of the Apple II and the Commodore 64. On its own it does nothing yet, but it already
needs three things: a place to sit, power, and its inputs held at a known level.

```pinout core.w65c02s highlight=2,4,6,8,21,36,38
```

## Seat it on the breadboard

Drag the processor from the inventory onto the [breadboard](part:core.breadboard) so that it straddles
the groove down the middle, pin 1 at the bottom left. Each of its 40 pins then sits on its own strip of
five holes, and the free holes of that strip are where you wire the pin.

## Give it power

Set the [5 V power module](part:core.power-module) beside the breadboard, or on it. It has two pins, and
while the workbench is switched on it holds one at 5 V and the other at ground; its green light shows it.

- Wire its [+5V](pin:core.power-module/1) pin to a red **+** rail.
- Wire its [GND](pin:core.power-module/2) pin to a blue **−** rail.

The breadboard has a pair of rails along each long edge, and they are not joined. Join them with two more
wires, **+** to **+** and **−** to **−**, so that both sides of the board are powered. Then power the processor:

- Wire [VDD](pin:core.w65c02s/8), pin 8, to a **+** rail.
- Wire [VSS](pin:core.w65c02s/21), pin 21, to a **−** rail.

To check a connection, hold **Alt** while pointing at a wire, a breadboard hole or a chip pin: the whole Net lights up (the Net trace) and shows its pin names.

## Tie its inputs high

An input left unconnected floats: it reads as 1 or 0 at random, and the processor misbehaves. Five
inputs must stay high for it to run, so wire each of them to a **+** rail:

| Pin | Name | What it does when low |
|---|---|---|
| 2 | [RDY](pin:core.w65c02s/2) | Holds the processor where it is |
| 4 | [IRQB](pin:core.w65c02s/4) | Asks for an interrupt |
| 6 | [NMIB](pin:core.w65c02s/6) | Asks for an interrupt that cannot be masked |
| 36 | [BE](pin:core.w65c02s/36) | Lets go of the address and data buses |
| 38 | [SOB](pin:core.w65c02s/38) | Sets the overflow flag |

Leave its outputs, such as the address lines `A0` to `A15`, unconnected: the processor drives them
itself, and wiring one to a rail would make it fight the rail.

Switch the workbench on. The processor is powered and waiting, but it has no clock yet: it will not take
a single step until something drives its *PHI2* pin.
