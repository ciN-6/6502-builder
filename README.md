# 6502 Builder

A browser game about building a 6502 computer on a breadboard, one stage at a time.

Play it online: https://cin-6.github.io/6502-builder/

## Run it locally

```powershell
python -m http.server 8502 --directory game
```

Then open http://localhost:8502. There's no build step and there are no dependencies.

## The C# desktop game

The game is being rewritten as a C# desktop application with an Avalonia view (`Docs/architecture.md`). It needs the .NET 10 SDK; `global.json` fixes the version (`Docs/DEPENDENCIES.md`). From the repository root:

```powershell
dotnet build
```

```powershell
dotnet test
```

```powershell
dotnet run --project src/RetroComputer.View
```

## How it plays

You build the circuit yourself, the way you would on a real breadboard:

- **Parts bin:** the W65C02S, jumper wires, 1 kΩ and 220 Ω resistors, LEDs, pushbuttons, and two ribbon cables (one for the address bus, one for the data bus) that run to the Arduino.
- **Breadboard:** each column of 5 holes (a–e or f–j) is one strip, and the rails run the full length of the board. The top and bottom rails are not connected to each other. Hover a hole to light up everything it connects to.
- **Modules off the board:** a 5 V bench supply, an adjustable clock module, a 10 MHz oscillator, and an Arduino Mega. Wires can run to any of them.
- **Electrical model:** the circuit is worked out from what you actually placed. A short across the supply trips the bench power. An LED wired straight across the supply burns out. An output tied to a rail releases the magic smoke. The Arduino reads whatever is really wired to its pins.

## Stage 1 — The bare processor (from `Docs/transcripts/stage-1.md`)

1. Seat the chip across the center gap.
2. Wire the supply to the rails, and the rails to VDD and VSS.
3. Tie the inputs high (RDY, IRQB, NMIB, BE, SOB).
4. Connect the clock module to PHI2.
5. Build a reset circuit: a 1 kΩ pull-up and a pushbutton to ground.
6. Put LEDs with 220 Ω resistors on A0–A4.
7. Plug in the address ribbon, share ground with the Arduino, and wire the clock to Arduino pin 2.
8. Plug in the data ribbon, and wire R/W to Arduino pin 3.
9. Hard-wire `$EA` onto the data bus with 1 kΩ resistors.
10. Single-step the reset sequence: 7 cycles ending with the vector at `$FFFC`/`$FFFD`, then the program starts at `$EAEA`.
11. Quiz: `$EA` is `NOP`, and it takes 2 cycles.

## Code

- `game/js/breadboard.js`: the board geometry, the parts bin, placing parts, and the net analysis (which pin connects to what)
- `game/js/cpu.js`: a cycle-exact W65C02S model (one bus cycle per clock edge), verified against the reference tests below
- `game/js/game.js`: the bench, the clocking, the Arduino sketch, the diagnostics and the mission engine
- `game/js/missions.js`: the stage definitions and their objective checks
- `game/js/buses.js`: the bus panel and the timing diagram
- `game/js/pins.js`, `game/js/opcodes.js`: the pinout, the datasheet notes and the opcode matrix

## CPU tests

`game/js/cpu.js` is checked against two reference suites:

- **Tom Harte's WDC 65C02 single-step tests.** For every opcode, each bus cycle (address, data, read or write) has to match the real chip, and so do the registers and memory afterwards.
- **Klaus Dormann's functional tests.** These are whole programs that exercise every 6502 and 65C02 instruction and flag.

```sh
sh tests/fetch-tests.sh          # about 60 MB; pass "full" for all ~1 GB of single-step tests
node tests/harte.js tests/data/harte
node tests/klaus.js tests/data/klaus/6502_functional_test.bin 3469
node tests/klaus.js tests/data/klaus/65C02_extended_opcodes_test.bin 24f1
```

Not covered by these suites: exactly when interrupts are sampled within an instruction, and the bus activity while RESB is held low.
