## Before writing code

Read `Docs/architecture.md`: which project owns what, which way dependencies point, how the view talks to the logic thread. Terms come from `CONTEXT.md`, reasons from `Docs/adr/`.

## Rules

Each rule says why; the compiler and the determinism analyzer already enforce what they can.

- **Glossary words, verbatim.** Use the `CONTEXT.md` terms as written in code, comments and commits. A new domain term goes into `CONTEXT.md` first. *Why:* tickets, code and docs share one language.
- **English** for code, comments, commits and ADRs; **French** for tickets.
- **Texts that teach stay in the workshop.** Tech explanations, Hints and Datasheets never mention Ben Eater or his videos, nor that the player is in a game or a simulation. State a limit as a fact about the build, or leave it to `Docs/`. *Why:* the author wants them to read as a real workshop's documents.
- **Test first** (skill `tdd`), the view included. *Why:* everything runs under `dotnet test`, the view through `Avalonia.Headless` with no window.
- **Parts go through the contract.** A part of `core` uses only `RetroComputer.Modding`; when the contract lacks something, extend the contract. *Why:* the game is the core mod, and a mod must be able to do whatever `core` does (ADR-0006).
- **The logic thread speaks in keys.** Emit message keys and typed arguments; `RetroComputer.Presentation` and the view translate and format. *Why:* switching language re-translates everything already shown.
- **The simulation loop is allocation-free and LINQ-free.** Allocate at recompilation only. *Why:* the garbage collector pauses every managed thread, the UI thread included; CI checks zero allocations.
- **Tests never wait on the wall clock.** A test advances simulated time or steps the logic (`Ui.Until` in the view tests, hand clocks elsewhere); in a view test the logic is `new SteppedLogic()`, never `StartLogicThread()` or a real `LogicThread`; no `Thread.Sleep`, no timeout loop on `DateTime` or `Stopwatch`. *Why:* a slow CI runner turns a wall-clock wait into a failure that has nothing to do with the code; an architecture test enforces it. A real logic thread runs on the wall clock, and `Ui.Until` only moves the simulated one, so it cannot wait for that thread.
- **Deterministic parts.** Take time and randomness from the contract (simulated time, the seeded source). *Why:* replaying a seed and comparing records depend on it.
- **Save format changes ship with a migration** and an old-version file in the tests, from the first published release (the first `v*` tag) on. Before it, the format changes freely: no player has a career to keep. *Why:* careers must survive every update (ADR-0005).
- **Measure speed on a Release build.** *Why:* Debug turns off JIT optimisations.
- **Implementation runs in subagents.** Asked to implement (a ticket, `/implement`), the main session reads the ticket, splits the work and checks the result; subagents write the code and the tests, each with the model the next rule picks. *Why:* the main session runs on the most expensive model.
- **Name the model of every subagent**, the cheapest that fits its task: `haiku` to read, search and summarise; `sonnet` to implement a ticket, merge a branch or fix review findings; `opus` for design calls and hard debugging. *Why:* a subagent with no model inherits its caller's, usually the most expensive.
- **Toolchain:** the .NET 10 SDK installed on the machine, version fixed by `global.json`; plain `dotnet` commands. Package versions in `Docs/DEPENDENCIES.md`. *Why:* one toolchain builds, tests and publishes everything (ADR-0010).

## Agent skills

### Issue tracker

Issues live in this repo's GitHub Issues, managed with the `gh` CLI. See `Docs/agents/issue-tracker.md`.

### Triage labels

Default vocabulary: needs-triage, needs-info, ready-for-agent, ready-for-human, wontfix. See `Docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `CONTEXT.md` at the repo root and ADRs in `Docs/adr/`. See `Docs/agents/domain.md`.
