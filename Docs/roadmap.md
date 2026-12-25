# Roadmap

The milestones of 6502 Builder, from the bare processor to 1.0, and what each one delivers. M1 to M3 are done and the techs of M4 are built, so stages 1 to 9 are playable (there is no stage 6 transcript); the milestones after them are only sketched and are cut when their turn comes.

Charted on the map [Carte : plan d'implémentation de 6502 Builder](https://github.com/ciN-6/6502-builder/issues/44); the reasons live in its tickets, named below. The architecture it builds on is `Docs/architecture.md`, its words `CONTEXT.md`, its reasons `Docs/adr/`.

## How milestones are cut

- **By content.** Each milestone covers an **arc** of `Docs/scenarios.md`: a skill the player could name, about the size of M1. Ticket: [Jalons après M1](https://github.com/ciN-6/6502-builder/issues/50).
- **Systems arrive as vertical slices** in the milestone of the first stage that uses them. Systems no stage needs get a systems milestone of their own, slipped between two arcs.
- **An instrument or a grade arrives with the first stage that uses it.**
- **Vertical slices, not layers.** Inside a milestone, a part is one issue that crosses every layer: data and class in `core`, engine if needed, rules, view model, view, persistence, integration test. Too big for one session, it splits into "logic" then "view", the view blocked by the logic. Ticket: [Ordre des tranches et pistes de M1](https://github.com/ciN-6/6502-builder/issues/49).
- **One GitHub Milestone per milestone.** Its issues are written in French, labelled `ready-for-agent`, test-first (`tdd`), and linked by native dependencies.
- **Commitment.** The order is firm through M4 (Faults, Blueprints, then M4); after that the list is indicative and reviewed at the end of each milestone.
- **Releases.** M1 publishes builds but no tag. The first `v*` tag opens early access; it was to close M2 and is not placed yet (see *Later, unplaced*). From it on, every save format change ships with a migration (`AGENTS.md`, ADR-0005).

## M1 — From the bare processor to assembly (stages 1 to 3) — done

[GitHub Milestone M1](https://github.com/ciN-6/6502-builder/milestone/1).

**Delivers.** The content of stages 1 to 3 of `Docs/scenarios.md` as the game's first six techs, playable on Windows, Linux and macOS: the W65C02S alone on a breadboard, then the clock, the reset circuit and the Arduino bus monitor, one part at a time; then a ROM, a NAND gate, a VIA and eight LEDs that blink; then the editor's assembly and LEDs that rotate. Underneath: the contract, the CPU, the assembler, the engine, the rules layer and its logic thread, the three channels, the mod loader with `core`, persistence, the career screen with its drawers, and the tech's explanation rendered from Markdown.

**Techs** ([Techs du premier jalon](https://github.com/ciN-6/6502-builder/issues/46); unlock by placement from [Débloquer une Tech par un geste](https://github.com/ciN-6/6502-builder/issues/45), ADR-0003):

| Tech | Unlock condition | Validation | Money |
|---|---|---|---|
| *A hard-wired NOP* | none (career start) | NOP | 80 |
| *A ROM full of instructions* | NOP record > 0 | Blink | 50 |
| *Assembly* | Blink record > 0 | Rotation | 50 |

Simulation speed stays at ×1 throughout M1; the clock module's 10 Hz grade starts the game and *Assembly* makes the 500 Hz grade available to buy. A shop exists, money can go into debt, and there are no orders. Every number is provisional.

**Tracks.** One scaffolding issue alone on the critical path, then three tracks by layer up to a first junction, then one vertical slice per part, a single slice track at a time, while the other tracks go on with what touches other files.

- **Track A, chips**: the chip contract and test bench, the determinism analyzer (before any part code), the W65C02S, its allocation guard and benchmark, then the assembler, which runs alongside the slices.
- **Track B, logic**: the minimal engine, the rules layer with the logic thread and the three channels, then the mod loader, a minimal `core` and *The bare processor*.
- **Track C, view**: the window, the shell and the `Localizer`, the career screen with its top bar and drawers, the drawn workbench with placing and wiring; then, alongside the slices, the tech's explanation document and the Tech panel.
- **Junction J1**: *The bare processor* playable end to end; persistence comes right after it, and each later slice saves its own state.
- **Slices**, in the order of the techs: clock module, reset, bus monitor (Arduino, console, NOP validation, hints), shop and debt, ROM (chip, hex editor, programmer), 74HC00, 65C22, LEDs and Blink, the editor's assembly, Rotation and the 500 Hz grade.
- **Closing**: the PC-margin benchmark and the cross-platform publish.

**Issues**, in order:

| Issue | Track | Blocked by |
|---|---|---|
| [Échafaudage de la solution C#](https://github.com/ciN-6/6502-builder/issues/61) | — | — |
| [Contrat des puces et banc d'essai](https://github.com/ciN-6/6502-builder/issues/62) | A | scaffolding |
| [Analyseur de déterminisme](https://github.com/ciN-6/6502-builder/issues/63) | A | scaffolding |
| [Port du W65C02S](https://github.com/ciN-6/6502-builder/issues/64) | A | chip contract |
| [Garde du zéro allocation et banc du CPU](https://github.com/ciN-6/6502-builder/issues/65) | A | W65C02S |
| [Assembleur](https://github.com/ciN-6/6502-builder/issues/66) | A | W65C02S |
| [Moteur minimal](https://github.com/ciN-6/6502-builder/issues/67) | B | chip contract |
| [Règles, fil logique et trois canaux](https://github.com/ciN-6/6502-builder/issues/68) | B | engine |
| [Chargeur de mods, core minimal et *The bare processor*](https://github.com/ciN-6/6502-builder/issues/69) | B | rules, analyzer, W65C02S |
| [Fenêtre, Shell et Localizer](https://github.com/ciN-6/6502-builder/issues/70) | C | scaffolding |
| [Écran de Career : barre du haut et Drawers](https://github.com/ciN-6/6502-builder/issues/71) | C | window |
| [Workbench dessinée, Inventory, pose et câblage](https://github.com/ciN-6/6502-builder/issues/72) | C | career screen, rules |
| [Document d'explication d'une Tech](https://github.com/ciN-6/6502-builder/issues/73) | C | window, mod loader |
| [Panneau Tech : rendu de l'explication](https://github.com/ciN-6/6502-builder/issues/74) | C | explanation document, workbench |
| [Jonction : *The bare processor* jouable](https://github.com/ciN-6/6502-builder/issues/75) | J1 | mod loader, workbench |
| [Persistance de la Career et du build](https://github.com/ciN-6/6502-builder/issues/76) | — | J1 |
| [Tranche : clock module (Tech *Clock*)](https://github.com/ciN-6/6502-builder/issues/77) | slice | persistence |
| [Tranche : résistance et bouton poussoir (Tech *Reset*)](https://github.com/ciN-6/6502-builder/issues/78) | slice | clock module |
| [Bus monitor : Arduino Mega et son sketch](https://github.com/ciN-6/6502-builder/issues/79) | slice | reset |
| [Bus monitor : Console et façade de l'Arduino](https://github.com/ciN-6/6502-builder/issues/80) | slice | Arduino |
| [Bus monitor : Validation NOP, Trial, Metric et Record](https://github.com/ciN-6/6502-builder/issues/81) | slice | Arduino |
| [Bus monitor : Hints et panneau Tech tree](https://github.com/ciN-6/6502-builder/issues/82) | slice | console, NOP, Tech panel |
| [Tranche : boutique et dette](https://github.com/ciN-6/6502-builder/issues/83) | slice | hints |
| [A ROM full of instructions : 28C256 et Tech](https://github.com/ciN-6/6502-builder/issues/84) | slice | shop |
| [A ROM full of instructions : Editor hex](https://github.com/ciN-6/6502-builder/issues/85) | slice | 28C256 |
| [A ROM full of instructions : Programmer](https://github.com/ciN-6/6502-builder/issues/86) | slice | hex editor |
| [Tranche : 74HC00](https://github.com/ciN-6/6502-builder/issues/87) | slice | programmer |
| [Tranche : 65C22 (ports et registres de direction)](https://github.com/ciN-6/6502-builder/issues/88) | slice | 74HC00 |
| [Tranche : LED, 220 Ω et Validation Blink](https://github.com/ciN-6/6502-builder/issues/89) | slice | 65C22 |
| [Assembly de l'Editor (Tech *Assembly*)](https://github.com/ciN-6/6502-builder/issues/90) | slice | Blink, assembler |
| [Validation Rotation et Grade 500 Hz](https://github.com/ciN-6/6502-builder/issues/91) | slice | assembly |
| [Banc de la marge du PC](https://github.com/ciN-6/6502-builder/issues/92) | closing | Rotation |
| [Publication multiplateforme de M1](https://github.com/ciN-6/6502-builder/issues/93) | closing | Rotation |

**Settled while writing the issues** (each stated in its issue, open to the author's review there):

- Operating a control (`SetControl`: the step button, the frequency selector) is not a change to the build for the trial, or single-stepping would break every trial.
- The snapshot also carries an immutable, versioned career summary (money, inventory, unlocked techs, records), shared by reference like the `Topology`.
- In M1 a resistor drives the far side weakly to a strong level it sees; an LED is lit when its anode is at 1 and its cathode at 0. Current, heat and burn-out come with M2.
- The Blink and Rotation judges read the eight LEDs of the main build ordered by their position along the breadboard, in either direction. Trials: NOP 16, Blink 8, Rotation 18 work units.
- Provisional prices for every M1 part, listed in the shop issue.
- A part id is spelt `core.w65c02s` everywhere, saves included.

**Measured, no threshold.** The PC's margin: simulated cycles per real second of *Assembly*'s reference build, in Release. The 1 MHz threshold belongs to M4. *Result: about 359,000 simulated cycles per real second (2.78 µs a cycle, the CPU clocked at 1 MHz), 0.36 of 1 MHz; a recompilation of the build takes 0.28 ms. Measured on 2026-12-16, Release, .NET 10.0.16, on a cloud Linux VM (Intel Xeon @ 2.10 GHz, 4 cores, Ubuntu 24.04): `bench/RetroComputer.Benchmarks`, `ReferenceBuildBenchmark`.*

**Not in M1.** Build undo, sound, French, orders and customers, parts that burn out, analog models, ghost parts and the mod list, blueprints.

## After M1

M2 and M3 are done and the techs of M4 are built; the rest is sketched only. Each milestone lists the decisions to take before cutting it into issues.

### M2 — Hello, world on an LCD (stage 4) — done

**Delivers.** The two character LCDs, the 8×1 then the 8×2, and the contrast potentiometer ([Milestone M2](https://github.com/ciN-6/6502-builder/milestone/2); sub-issues of [#276](https://github.com/ciN-6/6502-builder/issues/276): #277 analog nets, #278 analog LED, #279 potentiometer, #280 and #281 parts that burn out, #282 the 8×1 controller, #283 the 8×1 on the workbench, #284 the 8×2 and its backlight, #285 to #289 the validations and the two techs). *Built: the parts, the parts that burn out, the validations and the two techs, Hello, world! on one line (`core.hello-one-line`, the 8×1, the message scrolls) then Hello, world! on two lines (`core.hello-two-lines`, the 8×2, the message whole), written in English and in French.* **Parts that burn out** from excess current (an LED or a backlight without its resistor). **French**, the second language.

### M3 — Stack and RAM (stages 5 and 7) — done

**Delivers.** The 62256 RAM and address decoding. [Milestone M3](https://github.com/ciN-6/6502-builder/milestone/3); sub-issues of [tech RAM #330](https://github.com/ciN-6/6502-builder/issues/330): #331 the 65C22 holds the last byte of the data bus, #332 the RAM `core.as6c62256` and its Datasheet, #333 the `core.stack` validation, #334 the tech `core.subroutines-and-stack` (*built: the explanation and its five Hints in English and French, the reference build, the end of `core.hello-two-lines` without the paragraph that gave the failure away*), #335 the `core.subroutines` validation, #336 the tech `core.ram-for-stack` (*built: the explanation and its five Hints in English and French, its expected connections for the RAM, the reference build with a third 74HC1G00 and a third breadboard, money 20*).

### Faults (systems milestone)

**Delivers.** What happens to a wrong build, shown to the player. No GitHub Milestone: sub-issues of [#393](https://github.com/ciN-6/6502-builder/issues/393). Decisions: [map #373](https://github.com/ciN-6/6502-builder/issues/373).

- **Bus contention**: two drivers take a line to opposite levels; a chip heats, is damaged and may burn out (#389, #390, #391, and #392 for the tech that shows it). Not built.
- **Short circuits on screen** ([#273](https://github.com/ciN-6/6502-builder/issues/273)): the pins in contention flash, so that a chip that burns out does not look arbitrary.
- **Power supplies burn out on a short circuit** ([#291](https://github.com/ciN-6/6502-builder/issues/291)).

### Blueprints (systems milestone)

**Delivers.** Blueprints, blueprint books and pending parts (ADR-0009).

### M4 — 1 MHz (stages 8 and 9)

**Delivers.** Four techs, one after the other, from *RAM for the stack* on. Decisions: [map #395](https://github.com/ciN-6/6502-builder/issues/395) and [the techs of stages 8 and 9](https://github.com/ciN-6/6502-builder/issues/404). *Built: the four techs, each with its explanation and five Hints in English and French and its reference build, the oscilloscope and its probes, the crystal oscillator, the capacitor, ground bounce and ringing.*

| Tech | Stage | What the player lives | Success | Money |
|---|---|---|---|---|
| *Quiet power* (`core.quiet-power`) | 8 | With the clock module still in place, a full block sent to the LCD gets lost. The oscilloscope shows the false pulse on E, and a capacitor close to the 65C22 stops it. | The LCD shows `█Hello, ` then `world!` | 110 |
| *A clean 1 MHz clock* (`core.clean-clock`) | 8 | The crystal oscillator takes the clock module's place. The player lengthens its wire, sees the ringing and the program derail, then shortens it. | The oscilloscope sees a 1 MHz clock that rings (under 4.75 V while high), and a clean one, 1,000 periods each, in any order | 10 |
| *Waiting on the LCD* (`core.waiting-on-lcd`) | 9 | The clock is clean but the LCD loses instructions: `nop` padding, then polling the busy flag. | `Hello, ` then `world!` at more than 2,000 characters per second (simulated: 488 with 750 `nop`, 4,028 with the busy flag) | 10 |
| *A message in memory* (`core.message-in-memory`) | 9 | Prints a zero-ended string in a loop, padded so that character 41 starts the second line. | `6502` then `Builder` | 10 |

In *A clean 1 MHz clock* the failure is provoked by the player, so sensible wiring still never fails (ADR-0002).

**Intended gaps** (where stages 8 and 9 depart from the videos, `Docs/scenarios.md` has the detail):

- *Quiet power* succeeds with no capacitor if the program skips putting port B at `$00` before `$FF`: only seven outputs rise, and nothing bounces. The explanation insists on the step.
- *A message in memory* succeeds with a message written character by character, with no loop: the validation reads the screen, not the program.
- The Arduino Mega cannot follow 1 MHz: it reads one cycle in a hundred, and its validations judge nothing at that clock.
- A probe's ground, the capacitor's reach and the length from which a wire rings are fixed figures of the game, not those of any one breadboard.

It brings the **oscilloscope** and its two grades (100 MHz, then 200 MHz on sale when *A clean 1 MHz clock* is completed), the crystal oscillator, the 0.1 µF capacitor, and the ringing and ground bounce of ADR-0002. No new wire or breadboard grade. Stage 8's lessons on breadboard quality, attenuation, phase and harmonics are told at the end of *A clean 1 MHz clock*, not played. Exit criterion: 1.5 MHz on the bench with the build of *Waiting on the LCD*, oscilloscope included, on the reference machine (Ryzen 7 5800X, Windows 11). If it stays out of reach, M4 ships anyway: the simulation slows down and the top bar shows its real speed.

**Speed before M4, measured, no threshold.** The CPU clocked at 1 MHz, the simulation run as fast as the machine allows. Measured on 2026-12-24, Release, .NET 10.0.15, on a shared 4-core Linux cloud container (Intel Xeon @ 2.10 GHz, Ubuntu 24.04), not on the reference machine, with `dotnet run -c Release --project bench/RetroComputer.Benchmarks -- --filter '*ReferenceBuildBenchmark*'` (BenchmarkDotNet's default job):

| Reference build | Per cycle (mean, ± standard deviation) | Speed | One recompilation |
|---|---|---|---|
| *Assembly* | 3.72 µs ± 0.37 | 0.27 MHz | 0.24 ms |
| *RAM for the stack* | 3.38 µs ± 0.66 | 0.30 MHz | 0.38 ms |

The machine is noisy: an earlier run the same day, started while other work loaded it, gave 6.29 and 4.90 µs a cycle. So the gap between the two builds means nothing, and only figures taken on one quiet machine compare. *RAM for the stack*'s program has written its message before the measure starts: it times the CPU waiting in `jmp loop`, the RAM and the LCD idle.

**First optimisation of the net resolution (ticket #430), not the reference machine.** The engine counts what drives each net instead of walking its pins (`Docs/architecture.md`), with the same results on every reference build. Measured on 2026-12-24, Release, .NET 10.0.15, on a shared 4-core Linux cloud container (Intel Xeon @ 2.10 GHz, Ubuntu 24.04), on *Waiting on the LCD*'s build, oscilloscope included, its program waiting in `jmp loop`; before and after interleaved, under one lock:

| Measure, µs per cycle (median over the runs) | Before | After |
|---|---|---|
| Throwaway probe, 10 runs of 5 s each: median of each run | 2.18 | 1.74 |
| Same runs: fastest 100 ms of each run | 1.90 | 1.44 |
| `WaitingOnLcdBenchmark`, 4 runs each: median of each run | 2.40 | 2.41 |
| Same runs: minimum of each run | 1.88 | 1.55 |

The probe's median was lower after in 9 pairs of 10 (median ratio 0.73). BenchmarkDotNet's medians, spread from 1.8 to 3.0 µs on either side, show nothing: this machine is too noisy for them. Work counted per cycle, which noise does not touch: 18.7 nets resolved and 21 chip calls, both unchanged; pins walked to resolve them and call their parts, 177 before, 51 after. In the profile, `ResolveDirtyNets` goes from 45 % of the time to 27 %. What is left: the 65C22, 24 %; the LEDs' analog nets, under 1 % on this build at rest (11 % on *Assembly*'s, whose LEDs rotate).

**Second optimisation (ticket #431, its 65C22 part), not the reference machine.** The 65C22 drives its pins only when what it asks changes (`Docs/architecture.md`), with the same results on every reference build. It is still called 4 times a cycle on *Waiting on the LCD*'s build, 2 of them with no clock edge and no selection, and still reads 12 pins a call; the pins it drives go from 96 a cycle to 4.7 (from 98.7 to 5.3 on *Assembly*'s). Measured on 2026-12-24, on the same kind of machine as above, before and after interleaved, under one lock:

| Measure, µs per cycle (median over the runs) | Before | After |
|---|---|---|
| Throwaway probe, *Waiting on the LCD*, 10 runs of 5 s each: median of each run | 2.04 | 1.75 |
| Same runs: fastest 100 ms of each run | 1.54 | 1.31 |
| Same probe, *Assembly*: median of each run | 3.04 | 2.68 |
| Same runs: fastest 100 ms of each run | 2.19 | 1.91 |
| `WaitingOnLcdBenchmark`, 4 runs each: median of each run | 2.13 | 1.80 |
| Same runs: minimum of each run | 1.60 | 1.38 |

On *Waiting on the LCD*, the fastest 100 ms were lower after in 10 pairs of 10 (median ratio 0.84; the old code against itself, run in the same series: 0.997) and the median in 9 of 10. So about 15 % less time a cycle. Medians on this machine spread too widely to say more. **Still open in #431**: the LEDs' analog nets (under 1 % on *Waiting on the LCD* at rest, 11 % on *Assembly*), not touched, and the result on the reference machine.

**1.5 MHz is not shown to be met**: it is asked of the reference machine (Ryzen 7 5800X, Windows 11), where nothing was measured. To measure it there, from the repository root, on a quiet machine:

    dotnet run -c Release --project bench/RetroComputer.Benchmarks -- --filter '*WaitingOnLcdBenchmark*'

The threshold is held if the `Mean` of `Cycles` is 0.667 µs or less.

*The order is indicative from here on.*

### Circuit boards (systems milestone)

**Delivers.** Circuit boards and board designs (ADR-0008).

### M5 — Decimal and interrupts (stages 10 to 12)

**Delivers.** Three techs (names provisional), and the **simulation speed** ceiling raised above ×1.

| Tech | Stage | What the player lives |
|---|---|---|
| *Binary to decimal* | 10 | Writes the division by 10 and `push_char`; the digits first come out reversed. |
| *Hardware interrupts* | 11 | Wires a button to IRQB, where one press counts thousands of times, then to NMIB. |
| *Interrupts through the VIA* | 12 | Moves the button to CA1, meets contact bounce, debounces in software and pays for the delay. |

**Decide before cutting.** How the validation of *Binary to decimal* keeps the player from writing the number as text (supply the number, or fold the tech into the next one). Who presses the button: the player, or a part the validation drives. How much of contact bounce comes before M6's fine analog.

### M6 — PS/2 keyboard (stages 13 to 15)

**Delivers.** The keyboard, on the interrupt line, typing on the screen; the **multimeter**; fine analog (RC, thresholds, noise, the 74HC14's hysteresis).

### Modding (systems milestone)

**Delivers.** The `modding/` folder, the `dotnet new` template, the versioned contract, open to all (ADR-0006).

**Decide before cutting.** Orders and customers added by a mod; its first ticket settles them.

### M7 — SPI and timers (stages 16 and 17)

### M8 — Receiving RS-232 (stage 18)

**Delivers.** The **serial adapter**.

### M9 — Charge pump, MAX232 and 6551 (stages 19 to 22)

**Delivers.** The charge pump's analog model at its heart, the MAX232, the 6551 UART and talking through it.

### Sandbox, then 1.0

A small Sandbox milestone; **1.0** is all 22 stages, Modding and Sandbox included.

### Later, unplaced

Arduino sketches written by the player, the signal generator, the power supply.

Planned for M2, not built:

- **Orders and customers**: the product workbench, delivery and verdict; the first order asks for a display that shows a given message.
- **First sounds** (crackle, hum).
- **Early access and the first `v*` tag**; save migrations are owed from that tag on. **Decide before:** the distribution channel and updates, an open point of [Points laissés ouverts par la carte d'architecture](https://github.com/ciN-6/6502-builder/issues/42).
