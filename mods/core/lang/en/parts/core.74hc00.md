# 74HC00

The 74HC00 holds four independent two-input NAND gates in a 14-pin package. It is the glue of the computer: a few
gates are enough to tell each part which addresses are theirs.

```pinout core.74hc00
```

## Power

[VCC](pin:core.74hc00/14) takes +5 V and [GND](pin:core.74hc00/7) the ground. Without power, the outputs let go.

## The gates

Each gate has two inputs, `A` and `B`, and one output, `Y`. The output is low only when both inputs are high:

| A | B | Y |
|---|---|---|
| low | low | high |
| low | high | high |
| high | low | high |
| high | high | low |

| Gate | A | B | Y |
|---|---|---|---|
| 1 | [1A](pin:core.74hc00/1) | [1B](pin:core.74hc00/2) | [1Y](pin:core.74hc00/3) |
| 2 | [2A](pin:core.74hc00/4) | [2B](pin:core.74hc00/5) | [2Y](pin:core.74hc00/6) |
| 3 | [3A](pin:core.74hc00/9) | [3B](pin:core.74hc00/10) | [3Y](pin:core.74hc00/8) |
| 4 | [4A](pin:core.74hc00/12) | [4B](pin:core.74hc00/13) | [4Y](pin:core.74hc00/11) |

## Using a gate as an inverter

Wire both inputs of a gate to the same signal: the output is its opposite. A15 into [4A](pin:core.74hc00/12) and
[4B](pin:core.74hc00/13) gives, on [4Y](pin:core.74hc00/11), a line that is low when A15 is high.

## Rules to keep

- **Never leave an input floating.** A floating input reads noise, and so does the output it drives. Tie the inputs
  of a gate you do not use high.
- The outputs are strong: they drive the line high or low, they do not let go.
- The inputs switch around half the supply: below about 1.35 V a line reads low, above about 3.15 V it reads high at
  5 V. A signal between the two is noise for the gate.
- It answers in about 10 ns. The game gives the gates no delay.
