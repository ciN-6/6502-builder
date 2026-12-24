# 1 MHz crystal oscillator

A metal can that holds a quartz crystal and what makes it swing. Powered, it gives a clock of exactly 1 MHz, a square
wave, high half of the time and low the other half. There is nothing to set: no knob, no step button.

```pinout core.crystal-oscillator-1mhz
```

## Pins

The can has four legs, at the four corners of a 14-pin DIP, and keeps the numbers of that package. The dot on the can
marks pin 1.

- [1](pin:core.crystal-oscillator-1mhz/1): connected to nothing inside.
- [GND](pin:core.crystal-oscillator-1mhz/7): ground.
- [OUT](pin:core.crystal-oscillator-1mhz/8): the clock.
- [VCC](pin:core.crystal-oscillator-1mhz/14): +5 V.

Without its ground or its +5 V there is no clock, and OUT floats.

## Signal

| What | Value |
|---|---|
| Frequency | 1 MHz, a period of 1000 ns |
| Rise and fall times | 3 ns |
| Output resistance | 70 Ω |

## Using it

Put it across the groove and wire OUT to the processor's [PHI2](pin:core.w65c02s/37), and to the
[65C22](part:core.w65c22)'s PHI2 if there is one.

**Keep the clock wire short.** Edges of 3 ns are far sharper than those of the [clock module](part:core.clock-module):
at the end of a long wire the voltage overshoots and swings before it settles, and a swing deep enough counts as one more
clock edge.
