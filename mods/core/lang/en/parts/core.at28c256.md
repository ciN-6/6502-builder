# AT28C256

The AT28C256 is a 256 Kbit EEPROM: 32,768 bytes of memory that keep their content with the power off, and that
can be erased and written again. It is the ROM of your computer: the program lives in it.

```pinout core.at28c256
```

## Power

[VCC](pin:core.at28c256/28) takes +5 V and [GND](pin:core.at28c256/14) the ground. Without power its data
pins let go of the bus.

## Address and data

- **Address**: `A0` to `A14`, 15 lines, which select one of the 32,768 bytes. The processor's `A15` is not
  one of them: it is the line that tells the chip when to answer.
- **Data**: `I/O0` to `I/O7`. The chip drives them to show the byte it reads, or takes the byte it is given
  to write.

A new chip comes out of its package erased: every byte is `$FF`. The chip you buy costs {core.at28c256.price}.

## The three controls

All three are active low. The chip puts a byte on the data bus only when it is selected and asked to read:

| [CE](pin:core.at28c256/20) | [OE](pin:core.at28c256/22) | [WE](pin:core.at28c256/27) | What the chip does |
|---|---|---|---|
| low | low | high | Reads: drives the byte at the address on I/O0 to I/O7 |
| high | any | any | Not selected: lets go of the data bus |
| any | high | high | Output off: lets go of the data bus |
| low | high | low | Writes the byte on I/O0 to I/O7 at the address |

To use it as a ROM, tie [WE](pin:core.at28c256/27) high, [OE](pin:core.at28c256/22) low, and let the address
decoding drive [CE](pin:core.at28c256/20). With the 74HC00, an inverter on A15 gives a CE that is low for
`$8000` to `$FFFF`: the ROM answers in the upper half of the memory, and the reset vector at `$FFFC` is in it.

## Timings

| What | Value |
|---|---|
| Read access time | 150 ns at most after the address is stable |
| Byte write cycle | 10 ms at most; the chip is busy for that long |
| Page write | Up to 64 bytes in one cycle, with at most 150 µs between two bytes |
| Endurance | 10,000 write cycles |

In this game you do not write it in the circuit. Keep WE high and put the chip in the
[programmer](part:core.programmer), which writes and reads its 32,768 bytes for you. At the processor's speeds in the
game, the read access time is never a limit.

## Where the vectors go

The processor reads its vectors at the very end of the memory. With the ROM at `$8000`, the bytes at `$7FFA` to
`$7FFF` of the chip are the vectors: `$7FFC` and `$7FFD` hold the reset vector, low byte first. A chip full of `$FF`
sends the processor to `$FFFF`.
