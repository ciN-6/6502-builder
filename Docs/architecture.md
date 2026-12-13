# Architecture

How 6502 Builder is put together as a Godot 4 + C# desktop game: the projects and which way they depend, the threads, what each layer owns, how it is tested and shipped. It is the map an agent reads before opening an implementation ticket.

Three sources of truth, each holding one kind of thing:

- **Words**: `CONTEXT.md`. Every bold term below (Build, Streak, Ghost part…) means exactly what the glossary says.
- **Reasons**: `Docs/adr/`. This document states the structure and points at the ADR that explains it; it does not argue it again.
- **Content**: `Docs/scenarios.md` and `Docs/transcripts/` say what there is to learn and build. The JavaScript prototype in `game/` is the reference behaviour, above all `game/js/cpu.js` (cycle-exact, passes the Harte and Klaus suites) and `game/js/breadboard.js` (board geometry, net analysis).

Decisions were taken on the map [Carte : architecture de 6502 Builder en Godot 4 + C#](https://github.com/ciN-6/6502-builder/issues/1); each section names the ticket that holds the detail.

## Repository layout

```
RetroComputer.sln                     one solution at the root, every project below
modding/
  RetroComputer.Modding/              the contract: depends on nothing
  RetroComputer.Modding.Testing/      part test bench, shipped to modders
  RetroComputer.Analyzers/            Roslyn determinism analyzer (netstandard2.0)
  template/                           `dotnet new` template for a mod (points at the game by the MSBuild property GameDir)
src/
  RetroComputer.Simulation/           the engine: compiled circuit and powered-on state
  RetroComputer.Game/                 the rules layer: career, builds, persistence, mod loading, the three channels
  RetroComputer.Presentation/         pure view functions, no Godot
mods/
  core/                               the game's own content, as a mod
godot/                                Godot project: nodes and glue only
tests/
  RetroComputer.<Project>.Tests/      one per production project
  RetroComputer.Integration.Tests/    the game driven through the three channels, no Godot
  data/                               downloaded test suites (Harte, Klaus), git-ignored
bench/
  RetroComputer.Benchmarks/           BenchmarkDotNet, run by hand in Release
tools/                                toolchain install and launch scripts (Docs/DEPENDENCIES.md)
game/                                 the JavaScript prototype, reference only
```

## Projects and dependencies

Dependencies point one way, down this list. The compiler enforces it: a project only references what its row allows.

| Project | References | Owns |
|---|---|---|
| `RetroComputer.Modding` | nothing | The public contract: chip interface, part data schema, grades, controls and readings, `IPainter`, validation base, assembler engine, analog elements, conductor kinds, thermal parts, simulated time and seeded random. |
| `RetroComputer.Modding.Testing` | Modding | The part test bench: place a part, wire it, drive pins, advance simulated time, check levels. |
| `RetroComputer.Analyzers` | Roslyn only | The determinism analyzer, applied to every mod (`core` included) and to `RetroComputer.Simulation`. |
| `RetroComputer.Simulation` | Modding | Circuit compilation, the event-driven engine, net levels, chip state, analog and thermal models, burn-out. |
| `RetroComputer.Game` | Simulation, Modding | Career, workbenches and their builds, inventory, money, orders, tech tree, records, streaks, hints, undo, board designs, blueprints, persistence (a folder, not a project), mod loading, the logic thread and the three channels. |
| `mods/core` | Modding **only** | Every part, grade, validation and tech of the game, CPU included. |
| `RetroComputer.Presentation` | Game, Modding | Locale-aware number formatting, message formatting, decoding instrument readings, turning `IPainter` calls into a draw list. |
| `godot/` | Presentation | Scenes, nodes, input, drawing, translation import. Nothing testable lives here. |

Only `godot/` references GodotSharp (ADR-0001). `mods/core` sees the contract and nothing else, so it can do exactly what any mod can (ADR-0006). The engine never sees a career, money or a tech (ADR-0007).

Ticket: [Découpage de la solution et stratégie de tests](https://github.com/ciN-6/6502-builder/issues/13).

## Threads and the three channels

Two threads matter:

- **Godot's main thread** runs the view. It never touches the engine or the rules directly.
- **One logic thread**, a plain `System.Threading.Thread`, runs the rules layer and the simulation together (ADR-0007). It never touches the scene tree.

The view and the logic thread talk through three channels and nothing else:

1. **Commands**, view → logic. Immutable records numbered by the view, put on a `ConcurrentQueue`, applied between two slices of simulation (at most 4 ms of simulated time, and short in real time). Ids of parts and wires are chosen by the view. The logic thread alone decides: the view validates nothing ahead, and a refusal comes back as a `Rejected` event carrying the command number and a message key. Every desktop action (buying, orders, the editor, the programmer) is a command too. Instrument settings go through one generic `SetControl(partId, controlId, value)`.
2. **Snapshot**, logic → view. Continuous state; skipping one loses nothing. Triple-buffered (`Interlocked.Exchange`). The view requests one per displayed frame (`RequestSnapshot`, waking an `AutoResetEvent`), and the logic thread publishes it at the end of its current slice. It holds: cycle, simulated time, target and achieved simulation speed, running and power flags, `LastCommandId`; an immutable `Topology` shared by reference with a version number (the view redraws the build only when it changes); each net's instantaneous level and its fraction of time at 1 since the previous snapshot; each part's visual values averaged over the same window (an LED's brightness); each instrument's fixed-size reading; the current streak's progress. The view keeps no snapshot past its next read.
3. **Events**, logic → view. Discrete facts that must never be lost, on a queue: rejected command, short circuit (on transition only), simulation falling behind, power on, part burnt out, tech unlocked, order verdict, mod exception. Never one per cycle.

The prototype of this boundary lives on the branch `prototype/frontiere-vue-logique` (`prototypes/frontiere-vue-logique/core/Contract.cs`); it is throwaway, and in it the engine owns the build, which ADR-0007 overturns.

Tickets: [Frontière vue / logique](https://github.com/ciN-6/6502-builder/issues/11), [Rendu procédural et threads dans Godot C#](https://github.com/ciN-6/6502-builder/issues/5).

### Text crosses as keys

Nothing below `RetroComputer.Presentation` produces a sentence. The logic thread emits a message key and typed arguments: a raw identifier shown as is (`a13`, `74HC161`), a key to translate (`part.kind.wire`), or a number with a unit that the view formats for the locale (`1.00 MHz` in English, `1,00 MHz` in French). Silkscreen markings and pin names are never translated; each part carries a `NameKey`. The view keeps events, not sentences, so switching language re-translates the whole log. Translations are key-based CSV files imported by Godot, each mod's keys prefixed by its id; a tech's long explanation is one BBCode file per tech and per language. English ships first.

## The simulation engine (`RetroComputer.Simulation`)

Three layers, each derived from the one before:

1. The **Build**, owned by the rules layer: parts, wires (a wire is a path of points, since its length and distance to ground set its inductance), control values, chip contents.
2. The **compiled circuit**: nets found by union-find over breadboard strips, rails, wires and circuit-board traces; each net's lumped RLC and each driver's edge shape, computed here once. Recompiled whenever the build changes, including while it runs; chips that stay in place keep their state.
3. The **simulation state**: net values, chip internal state, temperatures, simulated time.

Rules of the engine:

- **Net value = level × strength**: `Strong0`, `Strong1`, `Weak0`, `Weak1`, `Z`, `X`. The strongest wins; two strong drivers that disagree give `X`, heat the chips and, past an energy threshold, burn one out.
- **Event-driven in simulated nanoseconds.** Sources schedule their edges; at each event combinational logic settles with no delay through a worklist of chips whose inputs changed; a net that does not settle goes `X`. A chip with its own crystal computes its timing internally and schedules only what it needs.
- **Hazards inside a cycle by local rules**, such as the CPU's addresses at `X` during tADS. Sensible wiring always works.
- **Analog without a general solver** (ADR-0002): an analog net is one node relaxing in closed-form exponentials, scheduling an event when it crosses a pin threshold; back to logic through pin thresholds (noise in the band, Schmitt hysteresis). One thermal node per part, cooled by heatsinks and fans. Parasitics only add events on nets whose ringing or ground bounce crosses a threshold.
- **Burn-out** is energy past a datasheet limit; a burnt part sets its outputs to `Z`, draws current and stays hot. An overloaded part reddens, smokes, then bursts; only that part is hurt.
- **Determinism is total**: same build, same **Seed**, same input log, same result. Floating inputs read seeded noise; power-up fills RAM and registers from the seed. Parts get simulated time and randomness only through the contract.
- **The loop does not allocate.** Allocation happens only at recompilation, because the garbage collector stops every managed thread, Godot's included.
- **A part's exception** switches its workbench off and raises an event naming the mod, the part and the exception; the same seed replays it.
- Only the workbench on screen is simulated.

Tickets: [Modèle de simulation du build](https://github.com/ciN-6/6502-builder/issues/2), [Modèles analogiques locaux](https://github.com/ciN-6/6502-builder/issues/8).

## The contract (`RetroComputer.Modding`)

The one interface every part goes through, the game's own included; when it is too slow or too narrow for a part of `core`, the contract changes, for everyone.

- **A part = data + an optional C# class.** Data (JSON): typed pins (input, Schmitt input, push-pull, tri-state, open drain, bidirectional, power, NC, analog) with their limits, footprint, package, grades, price, declared controls, visual channels and reading layout. The class implements the chip interface.
- **Chip interface**: two entry points, `OnInputsChanged` (during settling) and `OnScheduledEvent`; a context to read a pin, drive a pin (level or `Z`), schedule an event at t + delay, read an analog pin's voltage and list the passives wired between two of its pins. A chip sees neither nets nor other chips.
- **Analog elements** (per terminal, a conductance and equivalent voltage until the next regime change), **conductor kinds** (L and C from geometry), **thermal parts**.
- **Grades** on any part; **controls** (knob, switch, push-button, selector) the view drives through `SetControl`; **readings** of a fixed size the instrument fills in the simulation and draws itself.
- **Drawing**: the package is declared in data, plus an optional `Draw(IPainter)` with Godot-free primitives and translated, locale-formatted text.
- **Validations**: a class with a generator (inputs drawn from the seed, always through a part it hands the player) and a judge that reads only interface parts, never nets, wires or chip internals.
- **Assembler engine**: source → bytes, address → line, errors as keys with line and column, highlighting as typed segments, optional disassembler. A CPU part names its assembler; `core`'s is table-driven, so a 6502-family mod supplies only its table.
- **Versioned with semver**: another major version is refused, an older minor accepted.

`RetroComputer.Analyzers` forbids, in parts and the engine: unseeded randomness, wall-clock time, files, network, threads, mutable static state. Nothing is checked at load time.

The contract DLL, the analyzer and the `dotnet new` template ship with the game in a `modding/` folder; no NuGet package.

Tickets: [Modding](https://github.com/ciN-6/6502-builder/issues/20) (ADR-0006), [Tech tree et Validation](https://github.com/ciN-6/6502-builder/issues/9), [Instruments du joueur](https://github.com/ciN-6/6502-builder/issues/10), [Assembleur intégré](https://github.com/ciN-6/6502-builder/issues/4).

## The core mod (`mods/core`)

All the game's content, loaded first, by the same loader as any mod.

- **Parts**: chips, passives, the **Breadboard** (a part with grades whose strips and rails form nets), **Instruments** (Arduino with its tech-supplied sketches, oscilloscope, multimeter, power supply, signal generator, serial adapter), the **Programmer**.
- **The CPU** (W65C02S): `game/js/cpu.js` ported to a per-cycle state machine (micro-steps per opcode, an index advanced on each PHI2 edge), no `yield`, no allocation. It talks only through its pins and declares the opcode table the assembler shares. The instruction set the assembler accepts follows the CPU part in the build.
- **The assembler**: a small table-driven assembler for the subset of vasm oldstyle the scenarios use (dot directives always on). vasm is a byte-for-byte reference in tests only; its licence forbids shipping it.
- **Techs** as data files: Record thresholds, parts unlocked, the batch of parts, the simulation-speed ceiling, validation ids, order templates, text reference. Prerequisites are deduced from the validations the thresholds name; the graph is computed and checked at load.
- **Validations** and **order templates**.

## The rules layer (`RetroComputer.Game`)

Owns everything the player keeps (ADR-0007), and runs the logic thread.

- **Career**: workbenches (the main build's, one per product in progress), inventory, money (may go negative; the next payment clears debt first; better equipment grades only out of a positive balance), bought equipment grades, records, unlocked techs, open orders, board designs, the career's blueprint book, its mod list.
- **Editing a build**: update the build, push undo, break the streak, recompile, hand the circuit to the engine. Undo lives for the session and is cleared when a part burns out; the editor has its own undo.
- **Validations** run live whenever the build runs and their part is wired. On the main build they judge silently: a **Streak** of N work units sets **Metrics**, a complete streak may raise a **Record**, a tech unlocks when all its thresholds are met (ADR-0003, ADR-0004). **Hints** on request; a new **Seed** at each power-up, with "replay the same seed".
- **Orders**: "deliver" runs the validation over a streak on the product; the customer's verdict quotes at most three gaps, never a cause; each failed delivery lowers the profit, never below zero.
- **Circuit boards** from a selection, **board designs** kept in the career, fabrication as a short real-time wait in the background (ADR-0008). **Blueprints** placed with a labour cost and a proportional wait outside the simulation, **Pending parts** for locked techs, a global and a per-career **Blueprint book**, strings as versioned deflate + base64 JSON (ADR-0009). Waits resume on load; nothing advances while the game is closed.
- **Mod loading**: one `AssemblyLoadContext` per mod, resolving the contract from the game's own context so there is a single interface type; load order by dependencies then id, last wins on conflict, conflicts reported on the desktop; assemblies never unloaded, so opening a career with a different mod list restarts the game. Unknown ids are kept inert and rewritten unchanged; a placed part that is unknown or whose shape changed is a **Ghost part** and blocks power-on (ADR-0006).

Tickets: [Mesure de la Research](https://github.com/ciN-6/6502-builder/issues/3), [Tech tree et Validation](https://github.com/ciN-6/6502-builder/issues/9), [Supports du Build : breadboard et circuit imprimé](https://github.com/ciN-6/6502-builder/issues/21), [Blueprints](https://github.com/ciN-6/6502-builder/issues/28).

### Persistence

In `RetroComputer.Game/Persistence/`, pure C#, `System.Text.Json` with source generation; Godot only supplies the folder path (`user://`).

- `user://saves/<career>/career.json` (rules state, `mode: "career"`) and one file per workbench. A build is saved **powered off** (ADR-0005): parts by namespaced id (`core:w65c02s`) plus grade and a shape fingerprint, wires, burnt-out parts, control values, each programmable chip's source and bytes (and whether they are out of sync), non-volatile chip contents, the last seed. Breadboards are positioned parts; a circuit board is a part that refers to its board design.
- Writes are atomic (`.tmp` then rename, `.bak` of the previous file).
- Each file has an integer `schemaVersion`; pure migrations `vN → vN+1` run on `JsonNode` before deserialising, each tested against an old-version file committed in the tests. A file newer than the game is refused with a message and never overwritten.
- Saved every X minutes (setting, 2 by default, 1 to 10), on quitting, and when a tech unlocks. No manual save.
- `user://settings.json`, outside careers, versioned the same way.

Ticket: [Persistance](https://github.com/ciN-6/6502-builder/issues/12).

## The view (`RetroComputer.Presentation` and `godot/`)

- `RetroComputer.Presentation` holds every view function worth testing: formatting numbers and messages for the locale, decoding instrument readings (SPI, serial bytes), turning `IPainter` calls into a draw list.
- In `godot/`, one `Node2D` per part draws in `_Draw()`, redrawn only on `QueueRedraw()`. Separate layers: the static board, the build (redrawn when `Topology.Version` changes), the electrical state (when the snapshot changes), live instrument faces (each frame). Zoom by `Camera2D`, no redraw. Graphics are drawn by code, with no art assets.
- Screens: the **Workbench** (breadboards, instrument faces enlarged on a click, the programmer, power switch with "replay the same seed" beside it, streak progress in small), and the **Desktop** (editor, consoles, buying parts and grades, customers and orders, tech tree with records and hints, mod list, settings also reachable from the main menu).
- Godot exports C# only with a solution file: `godot/project.godot` points `dotnet/project/solution_directory` at the root, where `RetroComputer.sln` is committed.

## Tests

xUnit v3, `dotnet test` from the root, no Godot needed except for scenarios.

- **CPU**: Harte 65C02 (a subset each run, the full suite on demand or nightly) and Klaus Dormann, run against the CPU as a `core` part through the chip interface. Data is downloaded by script into `tests/data/`, never committed (GPL), cached in CI; missing data fails with the command to run, never skips.
- **Parts**: the `RetroComputer.Modding.Testing` bench, the same one modders get.
- **A reference build per tech** of `core`: a JSON build that completes a streak on each of the tech's validations, proving no tech is impossible.
- **Determinism**: same build, same seed, N cycles → a frozen state fingerprint.
- **Integration without Godot**, the pillar: a fake client talks to `RetroComputer.Game` only through the three channels, on the real logic thread, with the real mod loader loading `core`: career → streak → tech unlocked; save → reload; mod removed → ghost parts; order delivered → money.
- **Migrations**: every old-version save file committed in the tests loads.
- **Godot**: a home-made scenario runner (`--scenario <file>` on the export) injects `InputEvent`s, checks the scene tree and the commands sent, exits with an error code; a handful run in CI. Pixels are reviewed by the author.
- **Performance**: BenchmarkDotNet in Release, by hand (CPU loop, full main build, recompilation). The one CI guard: zero allocations in the simulation loop over N cycles. Speed is measured on a Release export; Debug, as the editor runs it, is about 4× slower.

## Toolchain and delivery

- The pinned toolchain (Godot 4.8 .NET, .NET SDK 10.0.405, export templates) installs into `.tools/` with `tools/install.ps1` and runs with `tools/godot.ps1`; pins live in `Docs/DEPENDENCIES.md`.
- CI on GitHub Actions: `dotnet test` on `ubuntu-latest`; export with `chickensoft-games/setup-godot@v2` then `godot --headless --export-release`; on a `v*` tag, GitHub releases and itch.io through butler. Unsigned macOS builds are blocked by Gatekeeper. Cross-exporting C# from one Linux runner is unproven; fall back to a three-OS matrix.

Tickets: [Installer Godot 4 .NET](https://github.com/ciN-6/6502-builder/issues/7), [Build et export Godot .NET dans GitHub Actions](https://github.com/ciN-6/6502-builder/issues/6).

## Left open

Not decided, so not to be decided inside an implementation ticket: raise it on the map instead.

- Distribution channel and updates; mod distribution (Steam Workshop, mod.io).
- Orders and customers added by a mod.
- The fate of the JavaScript prototype and the GitHub Pages site.
- A performance budget at maximum simulation speed.
- Layout and look and feel of the instrument faces and the desktop.
- Arduino sketches written by the player.
- Out of scope for this effort: tech tree content and balancing, the Sandbox mode, web export, touch, online features.
