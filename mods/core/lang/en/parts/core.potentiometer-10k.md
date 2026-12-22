# Potentiometer, 10 kΩ

A small blue trimmer. Between its two ends there is a fixed resistance of 10 kΩ; a wiper slides along it as you turn the
knob. Where the wiper stands decides what comes out of it: a voltage, anywhere between the two ends'. It is how you adjust
the [LCD](part:core.lcd-8x1)'s contrast.

## Pins

- [1](pin:core.potentiometer-10k/1): one end of the resistance.
- [2](pin:core.potentiometer-10k/2): the wiper. On the board it sits one row off the other two.
- [3](pin:core.potentiometer-10k/3): the other end.

Turned all the way one way, the wiper touches pin 1; all the way the other, pin 3. The knob turns through 280°, and
starts halfway.

## The divider

The wiper cuts the resistance in two, `R1` between pin 1 and the wiper and `R2` between the wiper and pin 3, with
`R1 + R2 = 10 kΩ`. With pin 1 at 0 V and pin 3 at 5 V, and nothing else drawing current from the wiper, its voltage is

`V = 5 V × R1 ÷ (R1 + R2)`

Halfway, that is 2.5 V; at the stops, 0 V or 5 V. Whatever is wired to the wiper loads the divider: an input that
takes no current changes nothing, a low resistance pulls the voltage down.

## Wiring it

| Wiring | Pins | What you get |
|---|---|---|
| Three wires | 1 to ground, 3 to +5 V, 2 to the input | A voltage you set from 0 V to 5 V |
| Two wires | 1 and 2 only, 3 left alone | A variable resistance, from 0 to 10 kΩ |
| Two wires, wiper tied to an end | 2 joined to 3, 1 and 3 used | The same variable resistance, with no end left floating |

Turn the knob while the circuit runs: the voltage follows at once, and nothing needs rebuilding. Turning it is not a
change to your build, and a trial under way goes on.
