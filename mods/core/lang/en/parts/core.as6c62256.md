# AS6C62256

The AS6C62256 is a 256 Kbit static RAM: 32,768 bytes of memory that you can read and write at any time. Unlike the
[EEPROM](part:core.at28c256), it forgets everything when the power goes off. It is the RAM of your computer: the stack
lives in it.

```pinout core.as6c62256
```

## Power

[VCC](pin:core.as6c62256/28) takes +5 V and [VSS](pin:core.as6c62256/14) the ground. Without power its data pins let go
of the bus.

## Address and data

- **Address**: `A0` to `A14`, 15 lines, which select one of the 32,768 bytes. The processor's `A15` is not one of them:
  it is the line that helps tell the chip when to answer.
- **Data**: `DQ0` to `DQ7`. The chip drives them to show the byte it reads, or takes the byte it is given to write.

The chip you buy costs {core.as6c62256.price}.

## The three controls

All three are active low. The sheet calls the first one `CE`; the video of the build calls it `CS`, for chip select. It
is the same pin, [CE](pin:core.as6c62256/20).

| [CE](pin:core.as6c62256/20) | [OE](pin:core.as6c62256/22) | [WE](pin:core.as6c62256/27) | What the chip does |
|---|---|---|---|
| low | low | high | Reads: drives the byte at the address on DQ0 to DQ7 |
| low | any | low | Writes: takes the byte on DQ0 to DQ7 and keeps it at the address; its outputs let go |
| high | any | any | Not selected: lets go of the data bus |
| low | high | high | Output off: lets go of the data bus |

A write lasts as long as CE and WE are both low, whatever OE. In the game, the byte on the bus goes in at the address
at once, follows every change of the byte, and if the address changes during the write, the new address is written
too. The chip wants the address steady for the whole write: that is why the clock goes into CE, which keeps the chip
quiet while the address is changing.

If one of the three controls is at no level, neither a read nor a write depends on it: the chip does nothing. OE does
not matter to a write. If an address or data line is at no level during a write, each doubtful bit is drawn from the
Seed, and the byte goes to one address only, perhaps the wrong one. If an address line is at no level during a read, the
data pins show no level either.

## It pins out like the EEPROM

The AS6C62256 has the same 28 pins as the [AT28C256](part:core.at28c256), in the same places, and the same wide
package: A0 to A14, the data pins, CE, OE and WE are on the same numbers. Only the names of the data pins and of the
ground change: `DQ0` to `DQ7` and `VSS` here, `I/O0` to `I/O7` and `GND` there. Tie WE to the processor's R/W line, not
high as for the ROM.

## Anything at power-on

The chip holds nothing of its own. Each time it gets its power, even if only its VCC wire was unplugged and plugged
back, its 32,768 bytes are anything at all, and they are lost when the power goes off. They are not part of your build
and the game does not save them: a program that counts on a zero will be wrong, one that writes before it reads will not.

## Timings

| What | Value |
|---|---|
| Access time | 55 ns at most |
| Address steady during a write | At least 50 ns before the end |
| Pulse width of a write | At least 45 ns |

## What the game does not simulate

- Time: the chip answers and writes at once, with no delay. At the speeds of the game, 55 ns is never a limit.
- A real chip may write a stray byte if the address moves while CE and WE are both low. In the game, the chip writes
  what it sees, and the processor of the game changes its whole address at once, so the chip never sees an address in
  transit: a circuit without the clock in CE works, where a real board might not.
- Supply current, noise, and the real chip's data retention voltage.
