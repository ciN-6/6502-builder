# A hard-wired NOP

A computer starts with its processor. Yours is a [W65C02S](part:core.w65c02s), a modern member of the 6502
family, the processors of the Apple II and the Commodore 64. On its own it does nothing yet: it needs a place to
sit, power, its inputs held at a known level, a clock, a reset, and something to read. Here you give it all of
that, and an [Arduino Mega](part:core.arduino-mega) to watch it work. The processor will run one instruction
forever: `NOP`, which does nothing.

```pinout core.w65c02s highlight=2,4,6,8,21,36,38
```

## Seat the CPU on the breadboard

Drag the processor from the inventory onto the [breadboard](part:core.breadboard) so that it straddles
the groove down the middle, pin 1 at the bottom left. Each of its 40 pins then sits on its own strip of
five holes, and the free holes of that strip are where you wire the pin.

## Give it power

Set the [5 V power module](part:core.power-module) beside the breadboard, or on it. It has two pins, and
while the workbench is switched on it holds one at 5 V and the other at ground; its green light shows it.

- Wire its [+5V](pin:core.power-module/1) pin to a red **+** rail.
- Wire its [GND](pin:core.power-module/2) pin to a blue **−** rail.

The breadboard has a pair of rails along each long edge, and they are not joined. Join them with two more
wires, **+** to **+** and **−** to **−**, so that both sides of the board are powered. Then power the processor:

- Wire [VDD](pin:core.w65c02s/8), pin 8, to a **+** rail.
- Wire [VSS](pin:core.w65c02s/21), pin 21, to a **−** rail.

To check a connection, hold **Alt** while pointing at a wire, a breadboard hole or a chip pin: the whole Net lights up (the Net trace) and shows its pin names.

## Tie its inputs high

An input left unconnected floats: it reads as 1 or 0 at random, and the processor misbehaves. Five
inputs must stay high for it to run, so wire each of them to a **+** rail:

| Pin | Name | What it does when low |
|---|---|---|
| 2 | [RDY](pin:core.w65c02s/2) | Holds the processor where it is |
| 4 | [IRQB](pin:core.w65c02s/4) | Asks for an interrupt |
| 6 | [NMIB](pin:core.w65c02s/6) | Asks for an interrupt that cannot be masked |
| 36 | [BE](pin:core.w65c02s/36) | Lets go of the address and data buses |
| 38 | [SOB](pin:core.w65c02s/38) | Sets the overflow flag |

Leave its outputs, such as the address lines `A0` to `A15`, unconnected: the processor drives them
itself, and wiring one to a rail would make it fight the rail.

Switch the workbench on. The processor is powered and waiting, but it has no clock yet: it will not take
a single step until something drives its *PHI2* pin.

## Add a clock

The processor takes every step on a tick of its clock. The [clock module](part:core.clock-module) gives it those
ticks, and lets you choose how fast they come, stop them, or give them one at a time.

```pinout core.w65c02s highlight=37
```

The module plugs into the breadboard by its three pins. Drop it so that each pin sits on its own strip, then wire
those strips:

- [GND](pin:core.clock-module/1) to a **−** rail;
- [+5V](pin:core.clock-module/2) to a **+** rail;
- [CLK](pin:core.clock-module/3), the clock itself, to [PHI2](pin:core.w65c02s/37), pin 37 of the processor.

While it is powered, the module drives *CLK* up and down: high half of the time, low the other half. With no
power, *CLK* floats, and the processor sees no clock.

The W65C02S is a *static* processor: it keeps everything it holds however long its clock waits. Unlike many
processors of its time, it does not mind being slowed down, stopped, or driven by hand.

| Control | What it does |
|---|---|
| The knob | Sets the frequency, in steps of 1, 2 and 5: up to {core.clock-module.grade.slow.frequency} for this module |
| The switch | **RUN** ticks on its own; **STEP** waits for the button |
| The button | In **STEP**, gives one clean pulse each time you press it |

Each rising and falling edge of *PHI2* is half of one cycle of the processor: on every cycle it puts a new
address on `A0` to `A15`. A faster module, at {core.clock-module.grade.fast.frequency}, will be for sale once
you have gone on from writing your programs in assembly.

## Wire the Arduino

All you see of the processor so far is sixteen address lines flickering. To see what it actually does, cycle by
cycle, you need an instrument that reads the whole bus on every clock pulse: an
[Arduino Mega](part:core.arduino-mega) running a small sketch, the *bus monitor*.

The Arduino lies on the workbench beside the breadboard, powered by its USB cable as soon as the workbench is on.
Its pins are inputs: it only listens. At each rising edge on [pin 2](pin:core.arduino-mega/2), its clock input, it
reads the address on the even pins 22 to 52, the data on the odd pins 39 to 53, and R/W on
[pin 3](pin:core.arduino-mega/3).

1. Wire the sixteen address lines, A15 first: [A15](pin:core.w65c02s/25) to [pin 22](pin:core.arduino-mega/22),
   A14 to pin 24, and so on down the even pins, to [A0](pin:core.w65c02s/9) on [pin 52](pin:core.arduino-mega/52).
2. Wire the clock module's [CLK](pin:core.clock-module/3) to [pin 2](pin:core.arduino-mega/2) too, so the
   Arduino reads the bus on the same edges the processor runs on.
3. Wire one of the Arduino's [GND](pin:core.arduino-mega/74) pins to a **−** rail.

Without the common ground the Arduino has nothing to measure the build's levels against: every line it reads is
noise. A line left unwired reads noise as well.

## Reset, seen on the bus

The processor starts wherever chance left it: its registers come up holding anything at all. Before it can run a
program it must be *reset*, and it must be reset on purpose, when you choose.

```pinout core.w65c02s highlight=40
```

[RESB](pin:core.w65c02s/40), pin 40, is the processor's reset input. The *B* at the end of its name says it is
**active low**: the processor is held in reset while the pin is at 0, and runs while it is at 1. Left floating, the
pin reads noise, and the processor resets whenever the noise dips low.

So the pin is held at 1 by default, and pulled to 0 only while you ask for a reset:

- a [1 kΩ resistor](part:core.resistor-1k) from RESB to the **+** rail, a *pull-up*: it brings a 1 to the pin,
  but only weakly;
- a [push-button](part:core.push-button) from RESB to the **−** rail: pressed, it ties the pin to ground, and that
  strong 0 wins over the weak 1 of the resistor.

Build it:

1. Plant the resistor from a free hole of RESB's strip to a strip of its own, at most six holes away, and wire
   that strip to a **+** rail.
2. Seat the push-button across the groove: the legs facing each other across it are joined inside, so each side
   of the button holds one column. Wire one side to RESB's strip and the other to a **−** rail.

A resistor never makes two strips one: each keeps its own level, and the resistor only lends a 1 where nothing
else drives the pin.

Put the clock in **STEP**, hold the button, give a pulse or two, then let go. The next seven pulses are the
*reset sequence*: two cycles at the program counter, three reads of the stack, then the processor reads the two
bytes of the *reset vector*, at `$FFFC` and `$FFFD`, and jumps to the address they hold. The Arduino shows each
of them.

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

## Step through it

7. Put the clock in **STEP**. Hold the reset button, give a pulse or two, and let go.
8. Step the seven cycles of the reset sequence. The last two read `$FFFC` and `$FFFD`, the *reset vector*: both
   read `$EA`, so the processor jumps to `$EAEA`.
9. Step on. The processor fetches `$EA` at `$EAEA`, then spends a second cycle reading `$EAEB`, where it fetches
   the next `NOP`: every two pulses the address moves on by one, forever, each line a read of `$EA`.
