# 6502 Builder

A browser game about building a 6502 computer on a breadboard, one stage at a time.

Play it online: https://cin-6.github.io/6502-builder/

## Run it locally

```powershell
python -m http.server 8502 --directory game
```

Then open http://localhost:8502. There's no build step and there are no dependencies.

## How it plays

You build the circuit yourself, the way you would on a real breadboard:

- **Parts bin:** the W65C02S, jumper wires, 1 kΩ and 220 Ω resistors, LEDs, pushbuttons, and two ribbon cables (one for the address bus, one for the data bus) that run to the Arduino.
- **Breadboard:** each column of 5 holes (a–e or f–j) is one strip, and the rails run the full length of the board. The top and bottom rails are not connected to each other. Hover a hole to light up everything it connects to.
- **Modules off the board:** a 5 V bench supply, an adjustable clock module, a 10 MHz oscillator, and an Arduino Mega. Wires can run to any of them.
- **Electrical model:** the circuit is worked out from what you actually placed. A short across the supply trips the bench power. An LED wired straight across the supply burns out. An output tied to a rail releases the magic smoke. The Arduino reads whatever is really wired to its pins.

## Stage 1 — The bare processor (from `Docs/stage-one.md`)

1. Seat the chip across the center gap.
2. Wire the supply to the rails, and the rails to VDD and VSS.
3. Tie the inputs high (RDY, IRQB, NMIB, BE, SOB).
4. Connect the clock module to PHI2.
5. Build a reset circuit: a 1 kΩ pull-up and a pushbutton to ground.
6. Put LEDs with 220 Ω resistors on A0–A4.
7. Plug in the address ribbon, share ground with the Arduino, and wire the clock to Arduino pin 2.
8. Plug in the data ribbon, and wire R/W to Arduino pin 3.
9. Hard-wire `$EA` onto the data bus with 1 kΩ resistors.
10. Single-step the reset sequence: 7 cycles, then `$FFFC`/`$FFFD`, then `$EAEA`.
11. Quiz: `$EA` is `NOP`, and it takes 2 cycles.

## Code

- `game/js/breadboard.js`: the board geometry, the parts bin, placing parts, and the net analysis (which pin connects to what)
- `game/js/cpu.js`: a model of the processor that runs one bus cycle per clock edge
- `game/js/game.js`: the bench, the clocking, the Arduino sketch, the diagnostics and the mission engine
- `game/js/missions.js`: the stage definitions and their objective checks
- `game/js/buses.js`: the bus panel and the timing diagram
- `game/js/pins.js`, `game/js/opcodes.js`: the pinout, the datasheet notes and the opcode matrix
