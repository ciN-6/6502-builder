# Bus monitor

The processor resets and runs, but all it shows you is sixteen address lines flickering. To see what it actually
does, cycle by cycle, you need an instrument that reads the whole bus on every clock pulse: an
[Arduino Mega](part:core.arduino-mega) running a small sketch, the *bus monitor*.

The Arduino lies on the workbench beside the breadboard, powered by its USB cable as soon as the workbench is on.
Its pins are inputs: it only listens. At each rising edge on [pin 2](pin:core.arduino-mega/2), its clock input, it
reads the address on the even pins 22 to 52, the data on the odd pins 39 to 53, and R/W on
[pin 3](pin:core.arduino-mega/3).

## Address, clock and ground

1. Wire the sixteen address lines, A15 first: [A15](pin:core.w65c02s/25) to [pin 22](pin:core.arduino-mega/22),
   A14 to pin 24, and so on down the even pins, to [A0](pin:core.w65c02s/9) on [pin 52](pin:core.arduino-mega/52).
2. Wire the clock module's [CLK](pin:core.clock-module/3) to [pin 2](pin:core.arduino-mega/2) too, so the
   Arduino reads the bus on the same edges the processor runs on.
3. Wire one of the Arduino's [GND](pin:core.arduino-mega/74) pins to a **−** rail.

Without the common ground the Arduino has nothing to measure the build's levels against: every line it reads is
noise. A line left unwired reads noise as well.

## Data and R/W

```pinout core.w65c02s highlight=26,27,28,29,30,31,32,33,34
```

4. Wire the eight data lines, D7 first: [D7](pin:core.w65c02s/26) to [pin 39](pin:core.arduino-mega/39), D6 to
   pin 41, and so on down the odd pins, to [D0](pin:core.w65c02s/33) on [pin 53](pin:core.arduino-mega/53).
5. Wire [R/W](pin:core.w65c02s/34) to [pin 3](pin:core.arduino-mega/3): 1 when the processor reads, 0 when it
   writes.

Each clock pulse now gives one line: the address in binary and in hex, the data, and `r` for a read or `W` for a
write.

## Hard-wire a NOP

There is no memory yet, so whatever the processor reads comes off a floating data bus. Give it something to read:
`$EA`, the opcode of `NOP`, which does nothing for two cycles. In binary `$EA` is `%11101010`.

6. Tie each data line through its own [1 kΩ resistor](part:core.resistor-1k): D7, D6, D5, D3 and D1 to a **+**
   rail, D4, D2 and D0 to a **−** rail.

The resistors only lend their level: when the processor writes, its strong outputs win over them, so nothing
burns.

## Step through the reset

7. Put the clock in **STEP**. Hold the reset button, give a pulse or two, and let go.
8. Step the seven cycles of the reset sequence. The last two read `$FFFC` and `$FFFD`, the *reset vector*: both
   read `$EA`, so the processor jumps to `$EAEA`.

## Watch the NOPs

9. Step on. The processor fetches `$EA` at `$EAEA`, then spends a second cycle reading `$EAEB`, where it fetches
   the next `NOP`: every two pulses the address moves on by one, forever, each line a read of `$EA`.
