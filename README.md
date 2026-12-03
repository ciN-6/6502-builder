# 6502 Builder

A browser game about building a 6502 computer on a breadboard, one stage at a time.

## Run it

```powershell
python -m http.server 8502 --directory game
```

Then open http://localhost:8502. No build step and no dependencies.

## Stage 1 — The bare processor (from `Docs/stage-one.md`)

1. Power the W65C02S (VDD and VSS).
2. Tie off the inputs (RDY, IRQB, NMIB, BE, SOB). Leave the outputs and NC unconnected.
3. Connect the clock module to PHI2.
4. Add a reset circuit on RESB.
5. Put LEDs on A0–A4.
6. Wire an Arduino Mega to the address bus, with the clock on pin 2 (interrupt).
7. Wire the data bus and R/W, and watch the processor read garbage.
8. Hard-wire `$EA` with 1 kΩ resistors and watch the address count up.
9. Single-step the reset sequence: seven cycles, then `$FFFC`/`$FFFD`, then `$EAEA`.
10. Quiz: `$EA` is `NOP`, and it takes 2 cycles.

Wiring mistakes have consequences. An output tied to a supply rail, reversed power, or a data line hard-wired against a write all release the magic smoke.

## Code

- `game/js/pins.js`: the pinout, datasheet notes and Arduino pin map
- `game/js/opcodes.js`: the W65C02S opcode matrix
- `game/js/cpu.js`: a model of the processor that runs one bus cycle per clock edge (each instruction is a generator)
- `game/js/missions.js`: the stage definitions and their objective checks
- `game/js/game.js`: the UI, the bench, the Arduino serial monitor and the mission engine
