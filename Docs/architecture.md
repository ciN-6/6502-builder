# Architecture

How 6502 Builder is put together as a C# desktop game with an Avalonia view: the projects and which way they depend, the threads, what each layer owns, how it is tested and shipped. It is the map an agent reads before opening an implementation ticket.

Three sources of truth, each holding one kind of thing:

- **Words**: `CONTEXT.md`. Every bold term below (Build, Streak, Ghost part…) means exactly what the glossary says.
- **Reasons**: `Docs/adr/`. This document states the structure and points at the ADR that explains it; it does not argue it again.
- **Content**: `Docs/scenarios.md` and `Docs/transcripts/` say what there is to learn and build. The JavaScript prototype in `game/` is the reference behaviour, above all `game/js/cpu.js` (cycle-exact, passes the Harte and Klaus suites) and `game/js/breadboard.js` (board geometry, net analysis).

Decisions were taken on the map [Carte : architecture de 6502 Builder en C# sur le bureau](https://github.com/ciN-6/6502-builder/issues/1); each section names the ticket that holds the detail.

## Repository layout

```
RetroComputer.slnx                    one solution at the root, every project below
modding/
  RetroComputer.Modding/              the contract: depends on nothing
  RetroComputer.Modding.Testing/      part test bench, shipped to modders
  RetroComputer.Analyzers/            Roslyn determinism analyzer (netstandard2.0)
  template/                           `dotnet new` template for a mod (points at the game by the MSBuild property GameDir)
src/
  RetroComputer.Simulation/           the engine: compiled circuit and powered-on state
  RetroComputer.Game/                 the rules layer: career, builds, persistence, mod loading, the three channels
  RetroComputer.Presentation/         view models and translation, plain C#, no UI toolkit
  RetroComputer.View/                 the Avalonia application: XAML, drawn controls, input, sound
mods/
  core/                               the game's own content, as a mod
tests/
  RetroComputer.<Project>.Tests/      one per production project
  RetroComputer.Integration.Tests/    the game driven through the three channels, no view
  RetroComputer.Allocation.Tests/     the zero-allocation guard, tiered compilation off
  data/                               downloaded test suites (Harte, Klaus), git-ignored
bench/
  RetroComputer.Benchmarks/           BenchmarkDotNet, run by hand in Release
global.json                           the .NET SDK version (Docs/DEPENDENCIES.md)
game/                                 the JavaScript prototype, reference only
```

## Projects and dependencies

Dependencies point one way, down this list: a project only references what its row allows. The compiler stops code from using a project it does not reference, and an architecture test in `RetroComputer.Integration.Tests` checks each project file against its row.

| Project | References | Owns |
|---|---|---|
| `RetroComputer.Modding` | nothing | The public contract: chip interface, part data schema, grades, controls and readings, `IPainter`, validation base, assembler engine and the table-driven assembler of the 6502 family, analog elements, conductor kinds, thermal parts, simulated time and seeded random. |
| `RetroComputer.Modding.Testing` | Modding | The part test bench: place a part (at a grade, with or without a chip), wire it, drive pins, operate its controls, advance simulated time, check levels, with its contacts and resistors joining the nets as in the engine; supplies modelled on request. |
| `RetroComputer.Analyzers` | Roslyn only | The determinism analyzer, applied to every mod (`core` included) and to `RetroComputer.Simulation`. |
| `RetroComputer.Simulation` | Modding | Circuit compilation, the event-driven engine, net levels, chip state, analog and thermal models, burn-out. |
| `RetroComputer.Game` | Simulation, Modding | Career, workbenches and their builds, inventory, money, orders, tech tree, records, streaks, hints, undo, board designs, blueprints, persistence (a folder, not a project), mod loading, the logic thread and the three channels. |
| `mods/core` | Modding **only** | Every part, grade, validation and tech of the game, CPU included. |
| `RetroComputer.Presentation` | Game, Modding | The view models, one per screen or panel (CommunityToolkit.Mvvm): what each screen shows and the commands it sends. The `Localizer`: translation tables, locale-aware number and message formatting. Explanation documents parsed from a tech's Markdown (Markdig). Decoding instrument readings, mapping event keys to sounds and synthesising them. |
| `RetroComputer.View` | Presentation | The Avalonia application: the window, XAML screens bound to the view models, controls drawn by code, `IPainter` over Avalonia's `DrawingContext`, the frame loop, input, sound output. Tested without a window (`Avalonia.Headless`). |

Only `RetroComputer.View` references Avalonia (ADR-0010); `RetroComputer.Presentation` is plain C# and its tests run without it. CommunityToolkit.Mvvm depends on no UI toolkit: it generates `INotifyPropertyChanged` and `ICommand` code at build time. `mods/core` sees the contract and nothing else, so it can do exactly what any mod can (ADR-0006). The engine never sees a career, money or a tech (ADR-0007).

Ticket: [Découpage de la solution et stratégie de tests](https://github.com/ciN-6/6502-builder/issues/13).

## Threads, loops and the three channels

Two threads matter, each running its own loop. No engine supplies a game loop: both are ours.

- **The UI thread** (Avalonia's dispatcher) runs the view. It never touches the engine or the rules directly.
- **One logic thread**, a plain `System.Threading.Thread`, runs the rules layer and the simulation together (ADR-0007). It never touches a control.

### The two loops

**The logic loop**, on the logic thread: apply the queued commands; simulate one slice (at most 4 ms of simulated time, short in real time); advance the validations; publish a snapshot if one was requested; then pace against the target simulation speed.

**The frame loop**, on the UI thread, in `RetroComputer.View`. `TopLevel.RequestAnimationFrame(callback)` calls back once, just before the next frame is rendered, with a timestamp; the callback asks for the next one, which makes the loop, in step with the display. Each frame, in this order:

1. Drain the event queue into the `ShellViewModel` (one-shot sounds included).
2. Take the latest snapshot, if one arrived.
3. Hand it to the `ShellViewModel` and, directly, to the drawn controls, which invalidate themselves. Net levels and averages are too many and change too often to be notified properties, so they never go through a view model.
4. Advance effects (smoke, particles) by the time elapsed since the previous frame, never by a fixed step: nothing assumes 60 frames per second.
5. Call `RequestSnapshot`.
6. Request the next frame.

Controls of the Desktop animate with Avalonia's own transitions and animations. View models never see a thread or the dispatcher.

While the window is minimised or hidden, Avalonia stops calling back and the view requests no snapshot; the simulation goes on at its set speed, so a streak under way runs to its end, and events wait in their queue (never one per cycle, so it stays small). Running earns nothing by itself (ADR-0003); the player switches the power off to stop.

### The three channels

The view and the logic thread talk through three channels and nothing else:

1. **Commands**, view → logic. Immutable records numbered by the view, put on a `ConcurrentQueue`, applied between two slices of simulation (at most 4 ms of simulated time, and short in real time). Ids of parts and wires are chosen by the view. The logic thread alone decides: the view validates nothing ahead, and a refusal comes back as a `Rejected` event carrying the command number and a message key. Every desktop action (buying, orders, the editor, the programmer) is a command too. Instrument settings go through one generic `SetControl(partId, controlId, value)`.
2. **Snapshot**, logic → view. Continuous state; skipping one loses nothing. Triple-buffered (`Interlocked.Exchange`). The view requests one per displayed frame (`RequestSnapshot` from a `TopLevel.RequestAnimationFrame` callback, waking an `AutoResetEvent`), and the logic thread publishes it at the end of its current slice. It holds: cycle, simulated time, target and achieved simulation speed, running and power flags, `LastCommandId`; an immutable `Topology` shared by reference with a version number (the view redraws the build only when it changes); each net's instantaneous level and its fraction of time at 1 since the previous snapshot; each part's visual values averaged over the same window (an LED's brightness); each instrument's fixed-size reading; the current streak's progress, length and start; and an immutable career summary (money, inventory, unlocked techs, equipment grades, records) shared by reference with a version number like the `Topology`, rebuilt only when one of them changes, so the view refreshes those panels only then. The view keeps no snapshot past its next read.
3. **Events**, logic → view. Discrete facts that must never be lost, on a queue: rejected command, short circuit (on transition only), simulation falling behind, power on, part burnt out, tech unlocked, order verdict, mod exception. Never one per cycle.

In `RetroComputer.Game`, `LogicLoop` holds the three channels and runs one slice at a time (a test may run its slices itself, as the allocation guard does); `LogicThread` runs it on the logic thread, waiting on the `AutoResetEvent` between slices. Commands are applied in a batch between two slices, then the build is recompiled once. The rules layer gets parts' data, and the instances of their classes, from a `PartRegistry`, and the techs and the validations from a `TechTree`, both filled by the mod loader; tests register parts and techs of their own. The view sees the channels as `ILogicChannels`, which both implement; a view test stands its own in their place.

At startup the view loads the mods from `mods/` beside the executable, reads the settings from the data folder and starts the logic thread with no career; until the player picks "New career" or a saved career, every command but `NewCareer` and `OpenCareer` is refused. Either gives the logic thread a career in place of the one played if any, which is saved if it changed, switched off and dropped; `OpenCareer` answers with a `CareerOpened` event carrying the saved drawers' layout, or a `Rejected` one, and the main menu comes back saying why. In `RetroComputer.Presentation`, every view model sends its commands through one `ViewChannels`, so the numbering is shared; the `ShellViewModel` drops the snapshots, and the refusals, of commands sent before the career shown started. The frame loop lives in `FrameLoop`, owned by the `MainWindow`: it drains the events into the `ShellViewModel`, which hands them to the career shown, and gives the latest snapshot to the shell and to each drawn control registered with it (`IFrameTarget`, such as the workbench's layers).

The prototype of this boundary lives on the branch `prototype/frontiere-vue-logique` (`prototypes/frontiere-vue-logique/core/Contract.cs`); it is throwaway, and in it the engine owns the build, which ADR-0007 overturns.

Tickets: [Frontière vue / logique](https://github.com/ciN-6/6502-builder/issues/11), [Rendu procédural et threads dans Godot C#](https://github.com/ciN-6/6502-builder/issues/5) (its threading only; the drawing moved to Avalonia), [Godot ou Avalonia pour la vue](https://github.com/ciN-6/6502-builder/issues/35).

### Text crosses as keys

Nothing below `RetroComputer.Presentation` produces a sentence. The logic thread emits a message key and typed arguments: a raw identifier shown as is (`a13`, `74HC161`), a key to translate (`core.part.kind.wire`), or a number with a unit that the view formats for the locale (`1.00 MHz` in English, `1,00 MHz` in French). Silkscreen markings and pin names are never translated; each part carries a `NameKey`. The view keeps events, not sentences, so switching language re-translates the whole log. English ships first.

- **Files**: one per language per mod, `<mod>/lang/<language>.json`, a flat table of key → text. Keys are written in full with the mod's id as prefix (`core.part.kind.wire`), so a mod can translate another mod by shipping its own file. Language files follow the mod load order: on a conflict the last mod loaded wins, as for any content.
- **Message syntax**: named arguments (`{freq}`) and a small subset of ICU MessageFormat, `{count, plural, one {…} other {…}}` and `{kind, select, …}`. Plural rules for English and French are hard-coded; each new language adds its own.
- **Fallback**: a key missing in the chosen language falls back to English, then to the key itself, so it shows; a test lists missing keys.
- **The `Localizer`** in `RetroComputer.Presentation` holds the current language, the loaded tables and the culture numbers are formatted with. Static texts in XAML use a markup extension of the view, `{l:T key}`, bound to the `Localizer`'s indexer (notified as `Item[]`), so they re-translate themselves. Dynamic texts (events, verdicts, consoles) are kept by the view models as messages (key and typed arguments); a view model exposes the formatted text and notifies it again when the language changes.

### A tech's explanation

A tech's long explanation is one Markdown file per tech and per language, `<mod>/lang/<language>/techs/<tech-id>.md`, beside the language's `.json`, named by the tech's full id as keys are (`core/lang/en/techs/core.the-bare-processor.md`). It follows the same rules as keys: a mod can translate or replace another mod's explanation by shipping the same path for that tech (the last mod loaded wins), a missing language falls back to English, and a test lists missing explanations.

- **Markup**: a subset of CommonMark, read by Markdig. Allowed: paragraphs, headings on two levels, bold and italic, inline code, fenced code blocks, bulleted and numbered lists, simple pipe tables. Raw HTML, images, web links and setext headings are refused, with file, line and column, and so is anything else: headings below level 2, indented code, quotes, rules. They stay in Markdig's pipeline so that the reader finds them where they are written rather than reading them as text. A fenced block names no language or `asm`, the Editor's assembly.
- **References**: a link whose target is `part:<part-id>` or `pin:<part-id>/<pin-number>`, such as `[RESB](pin:core.w65c02s/40)`. Hovering it highlights the part or the pin on the workbench and in the Inventory. An unknown part or pin is a load error.
- **Figures**: a fenced block whose info string names a figure kind is drawn by the game, not shown as code; the file stays valid CommonMark and reads as a code block on GitHub. M1 has one kind, `pinout <part-id> highlight=<pins>`, `<pins>` one pin number or several separated by commas (`highlight=40`, `highlight=2,4,6`), drawn from a DIP part's data, so its pin names are never translated. Mods declare further kinds through the contract (`IFigureKind`, from the mod's class). An unknown kind, or arguments the kind refuses, is a load error.
- **Values**: `{name}` inserts a named value, with the message syntax of the language files (`plural`, `select`), so `{core.clock-module.grade.fast.frequency}` reads `500 Hz`. Names carry the mod's prefix. The game publishes, for each part, `<part>.name`, `<part>.price`, `<part>.grade.<grade>.name` and `<part>.grade.<grade>.price`, and for each tech `<tech>.name`, `<tech>.money`, `<tech>.simulation-speed-ceiling`, `<tech>.batch.<part>` and `<tech>.threshold.<validation>.<metric>` (`GameValues`); a value with no data behind it yet, such as a grade's frequency, comes with that data. An unknown value is a load error. Values are never replaced inside inline code or code blocks; `\{` writes a literal brace. Values come from data and settings only, never from the simulation's state: the text is rebuilt when it is shown, when the language changes and when a named value changes, never per frame.
- **Hints** keep their written pointers as keys in `lang/<language>.json`, with the inline subset only (emphasis, inline code, references) and the same named values.
- **Reading**: the logic thread names only the tech. `RetroComputer.Presentation` parses the file into an immutable **explanation document** (blocks and inlines, references resolved, values formatted by the `Localizer`), tested without Avalonia: `ExplanationReader` reads one file, `TechExplanations` finds the files of the mods loaded and applies the fallbacks, `TechExplanation` holds the document a panel shows and reads it again on a change of language or of a named value. `RetroComputer.View` only turns that document into controls (see "The view").
- **An invalid file** in a mod (refused markup, unknown reference, value or figure kind, or a tech that does not exist) does not stop the mod from loading: every file is read once when mods load, and its errors (`TechExplanations.Errors`) show in the mod list with file and line, and the game shows the English explanation if it is valid, otherwise the file's raw text. For `core`, a test fails the build.

Ticket: [Balisage de l'explication d'une Tech](https://github.com/ciN-6/6502-builder/issues/48).

## The simulation engine (`RetroComputer.Simulation`)

Three layers, each derived from the one before:

1. The **Build**, owned by the rules layer: parts, wires (a wire is a path of points, since its length and distance to ground set its inductance), control values, chip contents.
2. The **compiled circuit**: nets found by union-find over breadboard strips, rails, wires and circuit-board traces; each net's lumped RLC and each driver's edge shape, computed here once. Recompiled whenever the build changes, including while it runs; chips that stay in place keep their state.
3. The **simulation state**: net values, chip internal state, temperatures, simulated time.

Rules of the engine:

- **Net value = level × strength**: `Strong0`, `Strong1`, `Weak0`, `Weak1`, `Z`, `X`. The strongest wins; two strong drivers that disagree give `X`, heat the chips and, past an energy threshold, burn one out.
- **Contacts and resistors** (`NetLinks`, in the contract): a part's contacts always made (a push-button's paired legs) merge their pins' nets at compilation; a contact a control makes (the button pressed) and a resistor are links between nets. While a contact is made its nets act as one: their drivers count together and a short through it is reported once. `SetControl` makes or breaks it at once, with no recompilation, so chips keep their state. A net no strong driver holds takes, besides its own weak drivers, what reaches it through resistors, weak: a pull-up gives `Weak1`, a strong driver on the pin wins, two resistors in series carry a weak level. Values follow from the drivers alone, so a resistor never feeds its own level back and cannot oscillate; this is M1's digital resistor, until analog nets give it volts.
- **Event-driven in simulated nanoseconds.** Sources schedule their edges; at each event combinational logic settles with no delay through a worklist of chips whose inputs changed; a net that does not settle goes `X`. A chip with its own crystal computes its timing internally and schedules only what it needs.
- **Hazards inside a cycle by local rules**, such as the CPU's addresses at `X` during tADS. Sensible wiring always works.
- **Analog without a general solver** (ADR-0002): an analog net is one node relaxing in closed-form exponentials, scheduling an event when it crosses a pin threshold; back to logic through pin thresholds (noise in the band, Schmitt hysteresis). One thermal node per part, cooled by heatsinks and fans. Parasitics only add events on nets whose ringing or ground bounce crosses a threshold.
- **Burn-out** is energy past a datasheet limit; a burnt part sets its outputs to `Z`, draws current and stays hot. An overloaded part reddens, smokes, then bursts; only that part is hurt.
- **Determinism is total**: same build, same **Seed**, same input log, same result. Floating inputs read seeded noise; power-up fills RAM and registers from the seed. Parts get simulated time and randomness only through the contract.
- **Power**: a chip runs only while its power pins are at 1 and its ground pins at 0; otherwise it is off, its outputs at `Z`, and at each power-on its state comes from the seed.
- **The loop does not allocate.** Allocation happens only at recompilation, because the garbage collector stops every managed thread, the UI thread included.
- **A part's exception** switches its workbench off and raises an event naming the mod, the part and the exception; the same seed replays it.
- **Observers**: the rules layer watches a validation's interface part through `SimulationEngine.Observe(partId, IPartObserver)`: the observer is called right after each call to the part's chip (for a part with no chip, when one of its nets changes), at the exact simulated time, and reads the part's pins without drawing noise and its reading; a generator may drive its pins. It allocates nothing; an exception it throws is the part's.
- Only the workbench on screen is simulated.

Tickets: [Modèle de simulation du build](https://github.com/ciN-6/6502-builder/issues/2), [Modèles analogiques locaux](https://github.com/ciN-6/6502-builder/issues/8).

## The contract (`RetroComputer.Modding`)

The one interface every part goes through, the game's own included; when it is too slow or too narrow for a part of `core`, the contract changes, for everyone.

- **A part = data + an optional C# class.** Data (JSON): typed pins (input, Schmitt input, push-pull, tri-state, open drain, bidirectional, power, ground, NC, analog) with their limits, footprint, package, grades, price, declared controls, visual channels and reading layout; for a part that holds others, such as the Breadboard, its holes and the groups of holes its metal joins (strips, rails). The data file may name the part's class, an `IPartClass` in the mod's assembly, for what a file cannot say: it makes the part's chip (the class that implements the chip interface) and gives the data held in code or generated, such as the opcode table, the drawing, or a breadboard's 830 holes; such data is never also in the file.
- **Chip interface**: four entry points, `OnPowerOn` (its supply came to the right level: draw the power-up state from the seed; a no-op by default), `OnInputsChanged` (during settling), `OnScheduledEvent` and `OnControlChanged` (the player operated one of its controls; a no-op by default); a context to read a pin, read a control and the part's grade, drive a pin (level, `Z`, or `X` for no defined level), schedule an event at t + delay, read simulated time, draw from the seeded source, read an analog pin's voltage and list the passives wired between two of its pins. A chip sees neither nets nor other chips. Events arrive in the order of simulated time and, at equal time, in the order they were scheduled, whichever chips scheduled them. The context allocates nothing.
- **Net values**: the rule that resolves a net's drivers (`NetDrivers`) is in the contract, so the engine and the test bench share it. The seeded source's algorithm (xoshiro256**) is fixed by the contract too: changing it changes every replay.
- **Contacts and resistors** in a part's data (`PartData.Contacts`, `PartData.Resistors`; `PinKind.Passive` for leads that drive nothing): pins joined inside the part, always or while a switch or push-button is on, and resistances between two pins. `NetLinks` holds the rule that gives the nets they touch their values (see the engine above), shared by the engine and the part test bench. A part with two leads may limit how far apart they reach (`TwoLeadPackage.MaxSpan`, in pin pitches; the rules layer refuses more, `core.rejected.leads-too-far`).
- **Analog elements** (per terminal, a conductance and equivalent voltage until the next regime change), **conductor kinds** (L and C from geometry), **thermal parts**.
- **Grades** on any part, each with its price, the quantities that set it apart (`GradeQuantity`, such as a clock module's 10 Hz, published as `<part>.grade.<grade>.<quantity>`) and how many positions of each selector it opens (`SelectorLimit`); **equipment** (`PartData.IsEquipment`) is bought once at a grade and kept; **controls** (switch, push-button, selector) the view drives through `SetControl`, each with its bounds on the part so the player operates it there; the chip reads a control (`IChipContext.Control`) and its grade (`IChipContext.Grade`) and hears of a change (`IChip.OnControlChanged`); **readings** of a fixed size (`PartData.Reading`, a `ReadingLayout` of fields, `Offset` giving where each starts) the instrument writes in the simulation through `IChipContext.Reading`; the engine and the part test bench keep each part's reading while it stays in place, and the snapshot copies it at the offset the `Topology` gives (a chip cannot yet write visual values).
- **Drawing**: the package is declared in data (DIP, module, two leads, wire, a part with holes, an instrument's board with its pins in headers, `HeaderPackage`, which lies loose on the workbench and is wired by its pins) and the view draws it with no mod code (a module's board grows to hold the controls placed on it); a part's data may add an `IPartDrawing` whose `Draw(IPainter)` draws over the package, `IPainter.Controls` and `IPainter.Grade` giving the values it shows, with toolkit-free primitives (lines, rectangles, ellipses, paths) and text, translated and locale-formatted from a key or shown as is for a marking. Coordinates are thousandths of an inch from the part's origin (a DIP's or a module's pin 1, the first lead, a board's holes' origin), and `IPainter.Pins` says where the part's pins are. It runs in the view, on the UI thread, never in the simulation. The part test bench ships a `RecordingPainter` to run a `Draw` against.
- **Validations** (`Validation.cs`): an `IValidation`, given by a mod's class, names its id, the key of its name (`NameKey`, its id by default), its **interface part** (by part id), its streak length and its `Metric`s, and makes a **judge** (`IJudge`) and an optional generator (`IGenerator`: inputs drawn from the seed, driven through the interface part; a validation that only watches has none). The judge reads only the interface part (`IInterfacePart`: its pins, as the net is and with no noise drawn, its reading, simulated time), never nets, wires or chip internals, and says what it sees through its `IJudgeContext`: `StartStreak` (nothing counts before), `WorkUnit`, `Break(Gap)` (the key of what it compared, what it expected and what it received, kept for the hints). A judge is made when the build is compiled; `Begin` then `Observe` after each call to the part's chip, allocating nothing. A `Metric` measures a complete streak (`StreakMeasure`: work units, start, end in simulated nanoseconds), higher is better, and the key of how one of its values is written (`ValueKey`, its `{value}` a number); the contract ships `Metric.WorkUnitsPerSecond`, whose text, `core.metric.work-units-per-second`, lives in `mods/core/lang/` as the assembler's errors do.
- **Assembler engine**: `IAssembler.Assemble(source)` gives an `AssemblerResult`: the image (`Origin`, `Bytes`, lowest address to highest, gaps zeroed), address → line (`AddressLines`, `LineAt`), errors as keys with typed arguments, line and column (`AssemblerError`), highlighting as typed segments (`SourceSegment`: mnemonic, operand, label, directive, number, string, comment, error); an optional `IDisassembler` reads bytes back. A CPU part names its assembler (`IPartClass.Assembler`, `PartData.Assembler`); The contract holds a table-driven one, `OldstyleAssembler` with its `OldstyleDisassembler` (`modding/RetroComputer.Modding/Assembler/`), so a 6502-family mod supplies only its table, the `OpcodeTable` (mnemonic, addressing mode, bytes, cycles of each of the 256 opcodes) the CPU part declares in its data, and builds `new OldstyleAssembler(table)`; `core` does exactly that. Its error keys (`AssemblerErrors`) keep the `core.asm.error.` prefix, and their texts live in `mods/core/lang/`, not in the contract: a mod using this assembler relies on `core` being loaded for them.
- **Named values**: a registry of typed values (`NamedValues` of `NamedValue`: a number, a number with a unit, money, a key to translate, a raw identifier) that explanations and hints insert by name; setting a value to something new raises `Changed`. The game publishes the data of every part and tech (name, price, a grade's frequency, the money a tech pays, its thresholds), and later the player's settings; a mod adds its own, prefixed with its id. A value is data, never simulation state.
- **Figure kinds** for explanations: `IFigureKind`, a fenced-block info string's first word and the code that reads the rest into an `IFigure`, which knows its bounds and draws itself through `IPainter`. `core` declares `pinout`.
- **A mod's class**: `IModClass`, named by the `class` of `mod.json` in the mod's assembly, gives what the mod adds beyond parts and techs: its figure kinds, its validations and its own named values.
- **Versioned with semver**: another major version is refused, an older minor accepted, a newer minor refused (`ContractVersion.Accepts`).

`RetroComputer.Analyzers` forbids, in parts and the engine: unseeded randomness, wall-clock time, files, network, threads, mutable static state. Nothing is checked at load time.

The contract DLL, the analyzer and the `dotnet new` template ship with the game in a `modding/` folder; no NuGet package.

Tickets: [Modding](https://github.com/ciN-6/6502-builder/issues/20) (ADR-0006), [Tech tree et Validation](https://github.com/ciN-6/6502-builder/issues/9), [Instruments du joueur](https://github.com/ciN-6/6502-builder/issues/10), [Assembleur intégré](https://github.com/ciN-6/6502-builder/issues/4).

## The core mod (`mods/core`)

All the game's content, loaded first, by the same loader as any mod.

- **Parts**: chips, passives (`core.resistor-1k`, two leads up to six holes apart, drawn with its colour bands; `core.push-button`, four legs across the groove, its legs facing each other joined inside, both sides joined while pressed; neither has a chip), the **Breadboard** (a part with grades whose strips and rails form nets), **Instruments** (Arduino with its tech-supplied sketches: `core.arduino-mega`, a `HeaderPackage` board whose fixed sketch, the bus monitor, logs A15–A0, D7–D0 and R/W at each rising edge of pin 2 into a ring of its reading, with a count and each pin's level, and reads noise from the seed on a floating line or without a common ground; later an oscilloscope, multimeter, power supply, signal generator, serial adapter), the **Programmer**.
- **The NOP validation** (`core.nop`, carried by *Bus monitor*, `NopValidation`): its judge reads the cycles the Arduino Mega's sketch logs (address, data, R/W at each rising edge of pin 2). A reset sequence (reads of `$FFFC`, `$FFFD`, then a fetch at the vector) opens a streak; a work unit is one NOP (a fetch of `$EA`, a read, the next fetch one address further); a write, another byte, another address, or more cycles logged than the ring holds between two calls break it. Streaks of 16, measured in work units per simulated second.
- **The CPU** (W65C02S): `game/js/cpu.js` ported to a per-cycle state machine (micro-steps per opcode, an index advanced on each PHI2 edge), no `yield`, no allocation. It talks only through its pins and declares the opcode table the assembler shares. The instruction set the assembler accepts follows the CPU part in the build.
- **The assembler** (in the contract, `modding/RetroComputer.Modding/Assembler/`; `core` passes it the W65C02S table, in `W65C02S.Assembler`): `OldstyleAssembler`, a small assembler driven by an `OpcodeTable`, for the subset of vasm oldstyle the scenarios use, as `vasm6502_oldstyle -Fbin -dotdir -wdc02` reads it (labels in column 1, indented instructions, `=`, `$`, `%` and decimal numbers, `+ - * / % & | ^ << >>` with vasm's precedence, `<` and `>` for a value's low and high byte, `.org`, `.word`, `.byte`, `.asciiz`, page zero chosen whenever an address fits, laid out again until nothing moves), and `OldstyleDisassembler`. The English texts of its `core.asm.error.*` keys are in `mods/core/lang/en.json`. It is stricter than vasm where vasm only warns (a value that does not fit is an error), and accepts the WDC instructions of the table (`rmb`, `smb`, `bbr`, `bbs`, `wai`, `stp`): the reference is `-wdc02`, which is `-c02` plus those. vasm is a byte-for-byte reference in tests only (`tests/RetroComputer.Mods.Core.Tests/Assembler/Programs/`, binaries committed with `regenerate.sh`); its licence forbids shipping it.
- **Techs** as data files: unlock conditions (Record thresholds, or a part placed on the main build for the tutorial's first steps), parts and grades unlocked, the batch of parts, the money paid on unlock, the parts of the desktop it opens (the editor, its assembly), the simulation-speed ceiling, validation ids, order templates, text reference. Prerequisites are deduced from the validations the thresholds name and from the techs that unlock the parts placed; the graph is computed and checked at load.
- **Validations** and **order templates**.
- **Explanations** of its techs, `lang/<language>/techs/<tech-id>.md`, and its class, `CoreMod`, which declares the `pinout` figure kind (`PinoutFigureKind`).
- **Built as a mod**: `mods/core/CoreMod.targets`, imported by a project that loads `core` as the game does (the executable, the view's tests and the integration tests), builds it and copies its assembly, `mod.json`, `parts/`, `techs/` and `lang/` into `mods/core/` beside that project's output. That project does not reference the core assembly, so the mod loader's copy is the only one it runs.

## The rules layer (`RetroComputer.Game`)

Owns everything the player keeps (ADR-0007), and runs the logic thread.

- **Career**: workbenches (the main build's, one per product in progress), inventory, money (may go negative; the next payment clears debt first; better equipment grades only out of a positive balance), bought equipment grades, records, unlocked techs, open orders, board designs, the career's blueprint book, its mod list.
- **Editing a build**: update the build, push undo, break the streak, recompile, hand the circuit to the engine. Undo lives for the session and is cleared when a part burns out; the editor has its own undo.
- **Operating a control is not editing the build**: `SetControl` keeps the control's value with the build (it is saved with it) but neither recompiles nor breaks the streak, or stepping a clock by hand would break every streak. The value goes straight to the running part (`SimulationEngine.SetControl`: the contacts it makes are made or broken, then `IChip.OnControlChanged`) and into a new `Topology` that differs only by it, so the view draws it. A selector turns only to the positions the part's grade opens; the snapshot's `StreakStart` says when the current streak began.
- **Equipment** (a part whose data says `equipment`, such as the clock module): the career keeps the grade it owns (`Career.EquipmentGrades`, in the career summary and in `career.json`). A tech's batch hands equipment out at its first grade unless the career owns one; it is placed at the owned grade and no other (`core.rejected.grade-not-owned`).
- **Validations** run live whenever the build runs and their interface part is on it, with nothing to start (`RetroComputer.Game/Validations/ValidationRun.cs`): at power-on and each time the build is compiled, every validation of the `TechTree` gets a new judge per copy of its interface part, watching it through the engine's observer; operating a control keeps them. On the main build they judge silently: a **Streak** of N work units opens when the judge starts it, breaks on a gap or a change to the build, and once complete starts the next at once; its **Metrics** are taken over it in simulated time, and a value above the **Record** raises it (`Career.Measured`), kept in the career, saved, and shown in the career summary; a rise checks the record thresholds, so a tech unlocks when all its unlock conditions are met: a record above its threshold, or in the tutorial a part placed on the main build (ADR-0003, ADR-0004). The snapshot shows the open streak furthest along. **Hints** on request; a new **Seed** at each power-up, with "replay the same seed".
- **Orders**: "deliver" runs the validation over a streak on the product; the customer's verdict quotes at most three gaps, never a cause; each failed delivery lowers the profit, never below zero.
- **Circuit boards** from a selection, **board designs** kept in the career, fabrication as a short real-time wait in the background (ADR-0008). **Blueprints** placed with a labour cost and a proportional wait outside the simulation, **Pending parts** for locked techs, a global and a per-career **Blueprint book**, strings as versioned deflate + base64 JSON (ADR-0009). Waits resume on load; nothing advances while the game is closed.
- **Drawers' layout** (`RetroComputer.Game/Drawers/`): the rules layer keeps it with the career, as the view last sent it (`SetDrawerLayout`, at most once a frame), without knowing the panels; the view arranges the drawers from it and drops ids it does not know.
- **Mod loading** (`RetroComputer.Game/Mods/`, `ModLoader`): one folder per mod, `mod.json` (id, version, the contract version it targets, dependencies, its assembly's file name if it has one, and the class in it, an `IModClass`), `parts/*.json`, `techs/*.json`, `lang/`; files read in name order with `System.Text.Json` source generation, a member a file's shape does not know being an error. One `AssemblyLoadContext` per mod, resolving the contract from the game's own context so there is a single interface type; load order by dependencies then id, last wins on conflict, conflicts reported on the desktop; assemblies never unloaded, so opening a career with a different mod list restarts the game. Unknown ids are kept inert and rewritten unchanged; a placed part that is unknown or whose shape changed is a **Ghost part** and blocks power-on (ADR-0006). A mod whose contract version is not accepted is refused, and so are the mods that depend on it or on a missing mod; the result lists the refused mods and the conflicts for the desktop's mod list. The result also holds the figure kinds (last mod loaded wins, the conflict listed) and the named values: those of the mods' classes, each prefixed with its mod's id or the mod is a `ModLoadException`, then those the game publishes from parts and techs. A file that cannot be read, or a tech tree with a cycle or an unknown id, is a `ModLoadException` naming the file. The language files and explanations are read by `RetroComputer.Presentation`, mod by mod in the load order the loader returns.
- **Techs** (`TechData`, `TechTree`): the career keeps the techs unlocked and, for each locked tech, the parts of its "part placed" conditions already placed on the main build. Placing a part or drawing a wire on the main build fills those conditions for good; when the logic loop takes a career, and after each placement, every tech whose conditions are all met unlocks (one with none at once): its batch goes into the inventory, its money is paid (clearing debt first), and a `TechUnlocked` event goes to the view; a record threshold is met once the record is above it, checked when a record rises.

Tickets: [Mesure de la Research](https://github.com/ciN-6/6502-builder/issues/3), [Tech tree et Validation](https://github.com/ciN-6/6502-builder/issues/9), [Supports du Build : breadboard et circuit imprimé](https://github.com/ciN-6/6502-builder/issues/21), [Blueprints](https://github.com/ciN-6/6502-builder/issues/28).

### Persistence

In `RetroComputer.Game/Persistence/`, pure C#, `System.Text.Json` with source generation; the view only supplies the folder, the per-user application data folder (written `<data>/` below).

- `<data>/saves/<career>/career.json` (rules state, `mode: "career"`, records by validation then metric, the drawers' layout) and one file per workbench. A build is saved **powered off** (ADR-0005): parts by namespaced id (`core.w65c02s`, the same spelling as keys and explanation references) plus grade and a shape fingerprint, wires, burnt-out parts, control values, each programmable chip's source and bytes (and whether they are out of sync), non-volatile chip contents, the last seed. Breadboards are positioned parts; a circuit board is a part that refers to its board design.
- Writes are atomic (`.tmp` then rename, `.bak` of the previous file).
- Each file has an integer `schemaVersion`; pure migrations `vN → vN+1` run on `JsonNode` before deserialising, each tested against an old-version file committed in the tests. A file newer than the game is refused with a message and never overwritten. The machinery exists from the first save; migrations are owed only from the first published release (the first `v*` tag) on, and until then the format changes freely at `schemaVersion` 1.
- Saved every X minutes (setting, 2 by default, 1 to 10), on quitting, and when a tech unlocks. No manual save.
- `<data>/settings.json`, outside careers, versioned the same way.

How it is built:

- `DataFolder` is the whole API: list the careers (most recent first, those this game cannot open marked), pick a new career's id (`career-1`, `career-2`…, given at its first save), save and load a career, load and save the settings. `VersionedFile` reads and writes one versioned file (migrations from a `SaveSchema`, refusals as `SaveRefusedException` with a message key), `AtomicFile` writes it. A file that is missing or cut short is read from its `.bak`; a newer file is never read from its `.bak`.
- Files are camelCase; a member the shape does not know makes the file unreadable. The workbench's file holds `lastSeed` (the seed lives on the `Workbench`, so "replay the same seed" survives a reload), `parts`, `wires`, `controls`; each part and wire carries its `ShapeFingerprint` (package, pin count, holes and their places).
- Until ghost parts exist, a career holding a part no mod provides, or whose shape or grade changed, is refused whole (`core.rejected.save-unknown-part`, `save-changed-part`) and left untouched.
- Saving runs on the logic thread, between slices: `LogicLoop` keeps whether the career changed since its last save, saves when the interval has passed (and wakes in time for it when switched off), at once when a tech unlocks, before another career takes its place, and in `Quit`, which `LogicThread.Dispose` calls after applying the commands already sent. Waiting for the next save allocates nothing; a save allocates, like a recompilation. A save that fails is a `SaveFailed` event, and the next one tries again.
- The main menu reads the list of careers from the UI thread; it only reads, and never sees a file half written. The view supplies `<data>/`: the user's application data folder, under `6502-builder`.

Ticket: [Persistance](https://github.com/ciN-6/6502-builder/issues/12).

## The view (`RetroComputer.Presentation` and `RetroComputer.View`)

The view is split in two (MVVM): `RetroComputer.Presentation` decides what is shown, in plain C#; `RetroComputer.View` shows it, in Avalonia (ADR-0010).

- **View models** (`RetroComputer.Presentation`, CommunityToolkit.Mvvm): one per screen or panel. They read the snapshot and the events the frame loop hands them, send commands, and expose what the screen shows; texts as described in "Text crosses as keys". They also decode instrument readings (SPI, serial bytes): `BusMonitorReading` reads the Arduino Mega's by the ids of its fields, so the `ConsoleViewModel` takes from its ring, at each snapshot, the cycles its count says it has not seen, as lines formatted as the sketch prints them (raw identifiers, never translated), with a translated line of the cycles missed when the count jumped past the ring, keeping its last 500 lines and saving none; the `ArduinoFaceViewModel` gives each pin its live level.
- **Screens** (`RetroComputer.View`): XAML bound to the view models with compiled bindings only (`x:DataType`); code-behind only for what is purely visual (pointer handling on the Workbench, focus).
- **Navigation**: a `ShellViewModel` exposes `CurrentScreen`, itself a view model: the main menu, or a career. The window shows it in a `TransitioningContentControl` (a fade). Inside a career there is one screen (ADR-0011): the workbench on screen in the centre, a fixed top bar, and four **drawers** holding panels as tabs; going to another workbench (the main build, a product in progress) changes the centre and nothing else. View model types map to views through explicit `DataTemplate`s in `App.axaml`, never the template's reflection-based `ViewLocator`. Navigation and the drawers' layout are tested on the view models alone.
- The Workbench is drawn by code in custom controls overriding `Render(DrawingContext)`, one per layer, each invalidated on its own: the static board (drawn once, the compositor keeps it), the build (when `Topology.Version` changes), the electrical state (each new snapshot), live instrument faces and effects such as smoke (each frame). They take the snapshot straight from the frame loop. Pens and brushes are immutable and cached. Zoom and pan are a transform on the layers' panel, with no redraw. Graphics are drawn by code, with no art assets. What is toolkit-free lives in `RetroComputer.Presentation`: the `WorkbenchViewModel` (the layout of the build per topology version, zoom and pan, gestures turned into commands with ids it chooses), the drawing of packages and of a build through `IPainter`, and the view's log (`ViewLog`); `RetroComputer.View` adds the `IPainter` over the `DrawingContext`, the layer controls, the pointer and the frame loop.
- **A mod's `Draw(IPainter)`** runs inside `Render`, on the UI thread, with `IPainter` implemented by the view directly over the `DrawingContext`: no intermediate draw list, since the compositor already keeps each control's drawing until it is invalidated. It reads the part's reading from the snapshot. If it throws, the view draws the part's package alone and writes the mod, the part and the exception to the view's log; nothing stops, since the simulation is untouched. What it drew before throwing is already on the `DrawingContext`, so the build layer draws once more, that part as its package alone from then on.
- The career screen (ADR-0011, ticket [Look and feel de la Workbench, du Desktop et de l'Arduino](https://github.com/ciN-6/6502-builder/issues/47)), in the graphic style of the prototype on the branch `prototype/avalonia-vue`; the layouts compared live on `prototype/look-and-feel` (variant D won):
  - **Top bar**, fixed: main menu, the workbench's name, power switch with "replay the same seed" beside it, streak progress in small, money, and one toggle per drawer.
  - **Centre**: the workbench, with breadboards, instruments and the programmer laid on it; zoom controls bottom right; "tech unlocked" announced at the top centre.
  - **Drawers**, each showing one tab at a time (no stacked groups), folded by a click on the active tab or its toggle, resized by their inner edge. Default arrangement: left, Inventory (open) and Shop; right, Tech (the current tech's explanation and hints, open), Tech tree and Editor; bottom, Console; top, folded, the enlarged faces of instruments and of the programmer. The rest of the desktop (customers and orders, mod list, settings) takes the same form when it arrives.
  - A panel appears only once a tech opens it or a part makes it useful (the Editor with *A ROM full of instructions*, the Console with *Bus monitor*, whose data lists it in `panels`, and the Arduino's face once the Arduino is placed), in its default drawer unless the player has already moved it.
  - The layout (each panel's drawer, the active tab, folded or open, sizes) is part of the career and saved in `career.json`, under stable panel ids. An id the game no longer knows is dropped and the default arrangement fills the gap; a new career starts from the default.
  - Faces: the Arduino Mega's shows its pins with their live levels and the sketch it runs; the programmer's shows its socket with "Read chip → Editor" and "Write from Editor". A sketch's text is a file of its mod, `<mod>/sketches/<sketch-id>.ino` (`core/sketches/core.bus-monitor.ino`), read once at startup (`Sketches`), the last mod loaded winning, and shown read only.
  - The Console is green on black in a fixed-width font and stays scrolled to its last line until the player scrolls up; it follows again once scrolled back to the bottom.
  - Gestures: drag a part from the Inventory onto the workbench to place it (it snaps to holes: a DIP straddles a breadboard's groove, pin 1 bottom left, every pin on its own strip; a module dropped near holes plugs its connector across strips, otherwise it lies loose and is wired by its pins); a click on a part's control operates it (a selector turns to its next open position, a switch flips, a push-button stays pressed while the button is held), each sending `SetControl`; drag from one hole to another to draw a wire; a part with two leads (a resistor, an LED) is picked in the Inventory by a click, then placed from one hole to another, its first lead in the first; right click or Delete removes a part or a wire back to the inventory; drag a chip from a breadboard onto the programmer lying on the workbench, and back; a click on an instrument or the programmer opens its face in the top drawer; wheel to zoom, middle button or space and drag to pan.
  - The **Editor** is AvaloniaEdit, highlighted from the assembler's typed segments.
  - The **Tech** panel draws the explanation document with the view's own renderer, not a Markdown control (they would parse the raw text again, past the references, values and figures): one `SelectableTextBlock` per block of text, a read-only AvaloniaEdit with the Editor's highlighting and a "copy" button per code block, a `Grid` per table, a control drawn by code per figure. Hovering a reference is found with `TextLayout.HitTestPoint`, since Avalonia has no hyperlink inline; the text stays selectable and wraps. Tested under `Avalonia.Headless` on the control tree it produces.
- Sound: **SDL3 + SDL3_mixer through the `SDL3-CS` bindings** (zlib; pins in Docs/DEPENDENCIES.md). The mixing runs in native code, so a garbage collection pause never starves the sound card.
  - `RetroComputer.Presentation` maps event keys to sounds and synthesises their PCM (beeps, clicks, crackle, hum) in plain C#, with no audio files. Only `RetroComputer.View` references SDL, behind a small `ISoundOutput`.
  - One-shot effects come from the event queue, loops (fan, hum) from the snapshot. Effects, ambience and music are tagged tracks, so each category has its own volume (`MIX_SetTagGain`), under a master gain (`MIX_SetMixerGain`).
  - The device mixer (`MIX_CreateMixerDevice`) is opened on the UI thread, the only call SDL ties to the main thread. When no device opens it returns NULL, never throws: the view plays nothing and goes on. No managed callback runs on the audio thread.
  - `SDL3-CS` mis-declares `MIX_LoadRawAudio` (a pointer to the spec pointer, which fails or plays garbage silently): the view declares its own `[LibraryImport]` taking `SDL_AudioSpec*`. `MIX_PlayTrack` takes its loop count from its options (`MIX_PROP_PLAY_LOOPS_NUMBER`), not from an earlier `MIX_SetTrackLoops`.

  Tickets: [Bibliothèque audio pour la vue Avalonia](https://github.com/ciN-6/6502-builder/issues/36), [Essai jetable : SDL3_mixer publié et sans périphérique](https://github.com/ciN-6/6502-builder/issues/37) (throwaway spike on the branch `prototype/sdl3-mixer`).

The prototype of this view lives on the branch `prototype/avalonia-vue`; it is throwaway.

## Tests

xUnit v3, `dotnet test` from the root, no window needed.

- **CPU**: Harte 65C02 (a subset each run, the full suite on demand or nightly) and Klaus Dormann, run against the CPU as a `core` part through the chip interface. Data is downloaded by script into `tests/data/`, never committed (GPL), cached in CI; missing data fails with the command to run, never skips.
- **Parts**: the `RetroComputer.Modding.Testing` bench, the same one modders get.
- **A reference build per tech** of `core`: a JSON build that completes a streak on each of the tech's validations, proving no tech is impossible. They are saved careers in `tests/RetroComputer.Integration.Tests/ReferenceBuilds/<tech>/`, opened as the main menu opens one (*Bus monitor*'s: `NopValidationTests`).
- **Determinism**: same build, same seed, N cycles → a frozen state fingerprint.
- **Integration without the view**, the pillar: a fake client talks to `RetroComputer.Game` only through the three channels, on the real logic thread, with the real mod loader loading `core`: career → streak → tech unlocked; save → reload; mod removed → ghost parts; order delivered → money.
- **Migrations**: every old-version save file committed in the tests loads.
- **View models**: plain xUnit, no Avalonia. Feed a view model snapshots and events, act on it, check what it exposes and the commands it sent; switch the language and check its texts. Most of the view's behaviour is tested here.
- **Translations**: every key used by `core` exists in English; missing keys in other languages are listed.
- **Mod drawing**: a part's `Draw` runs against a fake `IPainter` that records the calls.
- **View**: `Avalonia.Headless` under xUnit v3, kept for what is visual: it opens real screens with no window, injects mouse and keyboard input (a click through the zoom), waits for the logic thread, checks the commands sent, and captures rendered frames with Skia. Pixels are reviewed by the author.
- **Sound**: view tests use a fake `ISoundOutput` and check which sounds were asked for. One test drives the real SDL3_mixer with no device: a memory mixer (`MIX_CreateMixer` + `MIX_Generate`) must render a synthesised beep as non-silent PCM. A test that needs a device asks for SDL's `dummy` driver (`SDL_AUDIO_DRIVER=dummy`) before SDL starts; `ubuntu-latest` has no sound card.
- **Performance**: BenchmarkDotNet in Release, by hand (CPU loop, full main build, recompilation). The one CI guard: zero allocations in the simulation loop over N cycles. Speed is measured on a Release build: Debug turns off JIT optimisations.

## Toolchain and delivery

- The .NET 10 SDK, installed on the machine; `global.json` fixes its version (Docs/DEPENDENCIES.md). No engine, no export templates, no scripts: build, test and publish are plain `dotnet` commands.
- CI on GitHub Actions: `actions/setup-dotnet` reading `global.json`, `dotnet test` on `ubuntu-latest`; `dotnet publish` of `RetroComputer.View` self-contained and untrimmed for `win-x64`, `linux-x64` and `osx-arm64` (mods may call any runtime API, ADR-0010); the publish keeps only `SDL3` and `SDL3_mixer` from the SDL packages and drops their optional codec libraries (`gme` and `mpg123` are LGPL), since WAV, Ogg, FLAC and MP3 are built into SDL3_mixer; on a `v*` tag, GitHub releases and itch.io through butler. macOS needs an `.app` bundle, and unsigned builds are blocked by Gatekeeper.

Tickets: [Installer Godot 4 .NET](https://github.com/ciN-6/6502-builder/issues/7) and [Build et export Godot .NET dans GitHub Actions](https://github.com/ciN-6/6502-builder/issues/6) (their tests and release steps; the Godot parts and the local toolchain scripts are gone), [Godot ou Avalonia pour la vue](https://github.com/ciN-6/6502-builder/issues/35).

## Left open

Not decided, so not to be decided inside an implementation ticket: these points are gathered in [Points laissés ouverts par la carte d'architecture](https://github.com/ciN-6/6502-builder/issues/42); add a new one there.

- Distribution channel and updates; mod distribution (Steam Workshop, mod.io).
- Orders and customers added by a mod.
- The fate of the JavaScript prototype and the GitHub Pages site.
- A performance budget at maximum simulation speed.
- Arduino sketches written by the player.
- Out of scope for this effort: tech tree content and balancing, the Sandbox mode, a browser build (ADR-0010), touch, online features.
