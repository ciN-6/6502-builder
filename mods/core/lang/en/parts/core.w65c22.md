# W65C22

The W65C22 is WDC's versatile interface adapter, the VIA: two 8-bit ports that the processor drives as if they
were memory, plus timers, a shift register and interrupts. It is how the processor reaches the outside:
LEDs, an LCD, a keyboard.

```pinout core.w65c22
```

## Power

[VDD](pin:core.w65c22/20) takes +5 V and [VSS](pin:core.w65c22/1) the ground.

## Talking to the processor

- **Data**: [D0](pin:core.w65c22/33) to [D7](pin:core.w65c22/26), the processor's data bus.
- [R/WB](pin:core.w65c22/22) is the processor's R/W: high to read a register, low to write it.
- [PHI2](pin:core.w65c22/25) is the clock. The chip answers a read while PHI2 is high, and takes a write on its
  falling edge.
- [RESB](pin:core.w65c22/34), low, clears every port register: all the lines become inputs.
- **Chip selects**: the chip answers only when [CS1](pin:core.w65c22/24) is high and
  [CS2B](pin:core.w65c22/23) is low. Decode an address block with them.
- **Register select**: [RS0](pin:core.w65c22/38) to [RS3](pin:core.w65c22/35) pick the register. Wire them to A0 to A3.

## The registers

With the VIA at `$6000`, a register is at `$6000` plus its number:

| RS3-RS0 | Address | Name | What it is |
|---|---|---|---|
| 0 | `$6000` | ORB / IRB | Port B: write the output lines, read the pins |
| 1 | `$6001` | ORA / IRA | Port A: write the output lines, read the pins |
| 2 | `$6002` | DDRB | Direction of each port B line: 1 is an output, 0 an input |
| 3 | `$6003` | DDRA | Direction of each port A line: 1 is an output, 0 an input |
| 4-5 | `$6004`, `$6005` | T1C | Timer 1 counter, low and high |
| 6-7 | `$6006`, `$6007` | T1L | Timer 1 latch, low and high |
| 8-9 | `$6008`, `$6009` | T2C | Timer 2 counter, low and high |
| 10 | `$600A` | SR | Shift register |
| 11 | `$600B` | ACR | Auxiliary control |
| 12 | `$600C` | PCR | Peripheral control: how CA1, CA2, CB1 and CB2 react |
| 13 | `$600D` | IFR | Interrupt flags |
| 14 | `$600E` | IER | Interrupt enable |
| 15 | `$600F` | ORA / IRA | Port A with no handshake |

In this version of the game, the four port registers work: ORB, ORA, DDRB and DDRA. The others read `$00`
and ignore what you write; they come with the techs that need them.

## The ports

Port A is [PA0](pin:core.w65c22/2) to [PA7](pin:core.w65c22/9), port B is [PB0](pin:core.w65c22/10) to
[PB7](pin:core.w65c22/17). Each line is set on its own by its bit of the data direction register:

- DDR bit **1**: the line is an output, and shows the level of its bit in the output register.
- DDR bit **0**: the line is an input, and the register reads the level on the pin.

A reset clears every DDR, so every line starts as an input. To light eight LEDs on port B, write `$FF` to `$6002`, then a
pattern to `$6000`: `$55` lights every other LED, `$AA` the others.

## Interrupts and the control lines

[CA1](pin:core.w65c22/40), [CA2](pin:core.w65c22/39), [CB1](pin:core.w65c22/18) and [CB2](pin:core.w65c22/19) are
the control lines. [IRQB](pin:core.w65c22/21) is the interrupt request, open-drain: wire it to the processor's IRQB with
a pull-up. These lines come with the interrupt techs: here, they are drawn and not simulated yet.

## The data bus when nobody drives it

When no chip drives the data bus, this one does not let go of it: while powered, it holds each line of
[D0](pin:core.w65c22/33) to [D7](pin:core.w65c22/26) at the last level it saw there, selected or not, however long
the wait and with the clock stopped. Any chip that drives the line wins, and the line then holds the level it left. A
resistor on the line wins too, since the hold is weak. The other pins hold nothing: a [RESB](pin:core.w65c22/34) or a
[CS2B](pin:core.w65c22/23) left unconnected stays unstable.

Do not count on that byte: it is only what the last cycle left behind, not data. The processor that reads a memory
which does not answer gets that byte, and no more. Power-up leaves each line at a random level, kept until something
drives it.

Power-up leaves the registers at random values until the first reset: reset the chip before you trust a port.
