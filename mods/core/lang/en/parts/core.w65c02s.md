# W65C02S

The W65C02S is WDC's modern, fully static version of the 6502, the processor of the Apple II and the
Commodore 64. It reads and writes one byte at a time on an 8-bit data bus and reaches 64 KiB of memory
through a 16-bit address bus. It has no memory and no clock of its own: both come from the parts you wire to it.

```pinout core.w65c02s
```

## Power

[VDD](pin:core.w65c02s/8) takes the positive supply and [VSS](pin:core.w65c02s/21) the ground. The processor
runs only while VDD is high and VSS is low.

## The buses

- **Address bus**: `A0` to `A15`. The processor drives them, except while [BE](pin:core.w65c02s/36) is low,
  when it lets them go.
- **Data bus**: `D0` to `D7`. A pin that reads on one cycle and drives on the next.
- [RWB](pin:core.w65c02s/34) tells which way the data goes: high when the processor reads, low when it writes.

## The clock

The processor takes its clock on [PHI2](pin:core.w65c02s/37). One bus cycle is one clock period: the
address is set while PHI2 is low and the data is read or written while it is high. The outputs
[PHI1O](pin:core.w65c02s/3) and [PHI2O](pin:core.w65c02s/39) repeat the clock for other parts.

## Inputs that stay high

These inputs act when they go low, so a processor that runs holds them high:

| Pin | Name | What it does when low |
|---|---|---|
| 2 | [RDY](pin:core.w65c02s/2) | Holds the processor where it is |
| 4 | [IRQB](pin:core.w65c02s/4) | Asks for an interrupt that can be masked |
| 6 | [NMIB](pin:core.w65c02s/6) | Asks for an interrupt that cannot be masked |
| 36 | [BE](pin:core.w65c02s/36) | Lets go of the address and data buses |
| 38 | [SOB](pin:core.w65c02s/38) | Sets the overflow flag |
| 40 | [RESB](pin:core.w65c02s/40) | Resets the processor; it starts again at the address stored at `$FFFC` |

## Status outputs

- [SYNC](pin:core.w65c02s/7) is high while the processor fetches the first byte of an instruction.
- [VPB](pin:core.w65c02s/1) is low while it reads an interrupt or reset vector.
- [MLB](pin:core.w65c02s/5) is low during the read-modify-write instructions.
- Pin 35 is not connected.

## Registers

| Register | Width | Role |
|---|---|---|
| A | 8 bits | Accumulator |
| X, Y | 8 bits | Index registers |
| S | 8 bits | Stack pointer, the stack lives in page 1 |
| PC | 16 bits | Program counter |
| P | 8 bits | Status flags: `N V - B D I Z C` |
