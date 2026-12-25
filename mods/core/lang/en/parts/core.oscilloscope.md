# Oscilloscope

An instrument for the workbench, not a part of your computer. It draws the voltage of a hole over time, on two channels
at once, each read by its own **probe**. It runs on its own mains lead, so it works as soon as the workbench is on. It
only listens: its probes drive nothing, and probing never changes what your build does.

## Probes

Each probe has two ends. Drag the **tip** from the oscilloscope to the hole you want to read, and the **ground** to a
hole of the ground rail. Drag an end to another hole to move it, or back onto the oscilloscope to unplug it. A probe
with an end unplugged, or with its ground on a line that is not at 0 V, reads 0 V.

## Keep the ground short

The ground end closes the loop the probe measures through. Up to 2 cm between tip and ground, what you see is what is on
the wire. Further apart, the loop rings on its own: the screen shows overshoot and ripple that your build does not have,
and more of it the further you go. Before you believe a ringing, bring the ground next to the tip.

## Bandwidth

An oscilloscope cannot show an edge faster than its **bandwidth** allows. A lower one draws every edge slower, and every
ringing smaller, than they are.

| Grade | Bandwidth | Price |
|---|---|---|
| {core.oscilloscope.grade.100-mhz.name} | {core.oscilloscope.grade.100-mhz.bandwidth} | {core.oscilloscope.grade.100-mhz.price} |
| {core.oscilloscope.grade.200-mhz.name} | {core.oscilloscope.grade.200-mhz.bandwidth} | {core.oscilloscope.grade.200-mhz.price} |

It is equipment: you keep the grade you bought. Its two probes come with it.

## Screen and controls

The screen is 10 divisions wide and 8 high. Each column of a trace keeps the lowest and highest voltage in it, so a
pulse far shorter than a column still shows as a spike.

| Control | What it does |
|---|---|
| TIME/DIV | The time one division stands for, from 1 ns to 5 ms |
| CH1 /DIV, CH2 /DIV | The voltage one division stands for, on each channel |
| SOURCE | The channel the trigger watches |
| SLOPE | Whether it triggers as the signal rises or as it falls |
| LEVEL | The voltage the signal must cross to trigger |
| TRIGGER | **Auto** draws even with no crossing, **Normal** only on a crossing, **Single** once, then holds |
| ARM | Gets **Single** ready for its next capture |

The oscilloscope's own tab shows the screen large. There a trace is dragged up or down, the **T** marks set the level and
the place of the trigger, the wheel sets the time per division, **Auto** frames the signal by itself, and two cursors
measure a time or a voltage.

Under the traces it measures, for each channel: the frequency, the rise time (from 10 to 90 %), and the highest and
lowest voltage on the screen.
