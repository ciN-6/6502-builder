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

Because the processor is static, the clock may be as slow as you like, or stopped: nothing is lost while it waits. This
is why the [clock module](part:core.clock-module) can run at {core.clock-module.grade.slow.frequency}, or one
step at a time.

Timings to keep in mind, from WDC's datasheet at 5 V:

| What | Value |
|---|---|
| Fastest clock | 14 MHz, a period of 70 ns |
| Clock rise and fall time | 5 ns at most, measured between about 1.5 V and 3.5 V |
| Supply voltage | 1.8 V to 5.25 V, with 5 V the rated one for 14 MHz |

The faster the clock, the shorter the time every part on the buses has to answer. A part that cannot answer in
time, such as a slow memory or an LCD, makes the processor read garbage.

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

## Reset and the vectors

Hold RESB low for at least two clocks, then let it go high: the processor spends 7 cycles on its reset sequence,
then reads two bytes at `$FFFC` and `$FFFD`, the **reset vector**, low byte first, and jumps there. The same way, the
last six bytes of the memory are three vectors:

| Address | Vector | Used by |
|---|---|---|
| `$FFFA`/`$FFFB` | NMI | The [NMIB](pin:core.w65c02s/6) input, on a falling edge |
| `$FFFC`/`$FFFD` | RESET | The [RESB](pin:core.w65c02s/40) input and power-on |
| `$FFFE`/`$FFFF` | IRQ and BRK | The [IRQB](pin:core.w65c02s/4) input, while the I flag is clear, and the `BRK` instruction |

Memory that answers nothing on the data bus gives the processor whatever the floating lines carry: noise, so a reset
with no memory wired sends it to a random address. If a [W65C22](part:core.w65c22) is on the bus, the lines are not
quite floating: the chip holds the last byte the bus carried, and the processor reads that one instead.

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
| S | 8 bits | Stack pointer, the stack lives in page 1: `$0100` to `$01FF` |
| PC | 16 bits | Program counter |
| P | 8 bits | Status flags: `N V - B D I Z C` |

The stack grows downwards: `JSR` and interrupts push the return address, so the memory at `$0100` to `$01FF`
must be RAM before a subroutine can come back. S holds no particular value after a reset: set it first, with `LDX #$FF` then `TXS`.

The Opcode sheet lists the instructions and the cycles each one takes: `NOP`, `$EA`, takes 2.
