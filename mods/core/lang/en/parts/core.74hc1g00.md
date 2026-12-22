# 74HC1G00

The 74HC1G00 is a single two-input NAND gate. The real chip is tiny; here it sits on a 6-pin adapter that straddles the
groove like a narrow DIP. One gate is enough to invert a signal or to decode a single address line.

```pinout core.74hc1g00
```

The pinout order follows the Nexperia 74HC1G00 sheet. The place of NC and VCC is that of a SOT-23 to DIP adapter.

## Power

[VCC](pin:core.74hc1g00/6) takes +5 V and [GND](pin:core.74hc1g00/3) the ground. Without power, the output lets go.
[NC](pin:core.74hc1g00/5) is connected to nothing inside the part.

## The gate

The gate has two inputs, [A](pin:core.74hc1g00/2) and [B](pin:core.74hc1g00/1), and one output,
[Y](pin:core.74hc1g00/4). The output is low only when both inputs are high:

| A | B | Y |
|---|---|---|
| low | low | high |
| low | high | high |
| high | low | high |
| high | high | low |

## Using the gate as an inverter

Wire both inputs to the same signal: the output is its opposite. A15 into [A](pin:core.74hc1g00/2) and
[B](pin:core.74hc1g00/1) gives, on [Y](pin:core.74hc1g00/4), a line that is low when A15 is high.

## Rules to keep

- **Never leave an input floating.** A floating input reads noise, and so does the output it drives.
- The output is strong: it drives the line high or low, it does not let go.
- The inputs switch around half the supply: below about 1.35 V a line reads low, above about 3.15 V it reads high at
  5 V. A signal between the two is noise for the gate.
- It answers in about 10 ns. The game gives the gate no delay.
