# Reset

The processor ticks, but it starts wherever chance left it: its registers come up holding anything at all. Before
it can run a program it must be *reset*, and it must be reset on purpose, when you choose.

```pinout core.w65c02s highlight=40
```

## RESB is active low

[RESB](pin:core.w65c02s/40), pin 40, is the processor's reset input. The *B* at the end of its name says it is
**active low**: the processor is held in reset while the pin is at 0, and runs while it is at 1. Left floating, the
pin reads noise, and the processor resets whenever the noise dips low.

So the pin is held at 1 by default, and pulled to 0 only while you ask for a reset:

- a [1 kΩ resistor](part:core.resistor-1k) from RESB to the **+** rail, a *pull-up*: it brings a 1 to the pin,
  but only weakly;
- a [push-button](part:core.push-button) from RESB to the **−** rail: pressed, it ties the pin to ground, and that
  strong 0 wins over the weak 1 of the resistor.

## Build it

1. Plant the resistor from a free hole of RESB's strip to a strip of its own, at most six holes away, and wire
   that strip to a **+** rail.
2. Seat the push-button across the groove: the legs facing each other across it are joined inside, so each side
   of the button holds one column. Wire one side to RESB's strip and the other to a **−** rail.

A resistor never makes two strips one: each keeps its own level, and the resistor only lends a 1 where nothing
else drives the pin.

## Watch the reset

Put the clock in **STEP**, hold the button, give a pulse or two, then let go. The next seven pulses are the
*reset sequence*: two cycles at the program counter, three reads of the stack, then the processor reads the two
bytes of the *reset vector*, at `$FFFC` and `$FFFD`, and jumps to the address they hold. Watch `A0` to `A15` on
each pulse to see it.
