# Clock

The processor is powered, but it does not move: every step it takes, it takes on a tick of its clock. The
[clock module](part:core.clock-module) gives it those ticks, and lets you choose how fast they come, stop
them, or give them one at a time.

```pinout core.w65c02s highlight=37
```

## Plug in the clock module

The module plugs into the [breadboard](part:core.breadboard) by its three pins. Drop it so that each pin sits
on its own strip, then wire those strips:

- [GND](pin:core.clock-module/1) to a **−** rail;
- [+5V](pin:core.clock-module/2) to a **+** rail;
- [CLK](pin:core.clock-module/3), the clock itself, to [PHI2](pin:core.w65c02s/37), pin 37 of the processor.

While it is powered, the module drives *CLK* up and down: high half of the time, low the other half. With no
power, *CLK* floats, and the processor sees no clock.

## Run it slowly, or one step at a time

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
