# Clock module

A small board that ticks. It gives the processor the clock it does not have, and lets you choose how fast, stop,
or step it by hand.

## Pins

- [GND](pin:core.clock-module/1): ground.
- [+5V](pin:core.clock-module/2): the supply.
- [CLK](pin:core.clock-module/3): the clock, a square wave, high half of the time and low the other half. With no
  power, CLK floats and the processor sees no clock.

Wire CLK to the processor's [PHI2](pin:core.w65c02s/37), and to the [65C22](part:core.w65c22)'s PHI2 once it is there.

## Controls

| Control | What it does |
|---|---|
| The knob | Sets the frequency: 1, 2 and 5 times each power of ten, up to what its grade allows |
| The switch | **RUN** ticks on its own; **STEP** waits for the button |
| The button | In **STEP**, gives one clean pulse each time you press it, with no bounce |

## Grades

| Grade | Highest frequency | Price |
|---|---|---|
| {core.clock-module.grade.slow.name} | {core.clock-module.grade.slow.frequency} | {core.clock-module.grade.slow.price} |
| {core.clock-module.grade.fast.name} | {core.clock-module.grade.fast.frequency} | {core.clock-module.grade.fast.price} |

You start with the slow one, which is enough to watch each cycle. The fast one comes later. A module is equipment: you
keep the grade you bought. Neither is near the processor's 14 MHz: the processor is not the limit.
