# 6502 Builder

An educational game where the player builds a 6502 computer on a breadboard and programs it, advancing through a tech tree. `Docs/scenarios.md` is the source material for what there is to learn and build.

## Language

**Build**:
The player's computer as placed on the bench: parts, wires, and the contents of programmable chips. There is one continuous build that grows as the game advances.
_Avoid_: Circuit, project, save

**Research**:
The progress the player's running build produces; how fast it accrues depends on the player's algorithm and on how efficient the circuit is.
_Avoid_: Points, score, XP

**Tech**:
One node of the tech tree that the player unlocks with research; it carries the explanation of what to build or program next.
_Avoid_: Mission, objective, step, stage

**Tech tree**:
The graph of techs and their prerequisites; it is the only way the game advances.
_Avoid_: Campaign, stages, levels

**Validation**:
The check that the build does what an unlocked tech describes; when it fails it reports the symptom, never the cause, and the player finds the bug.
_Avoid_: Test, grading, objective check

**Sandbox**:
A secondary build where the player experiments with the techs already unlocked; it produces no research, and builds can be copied between it and the main build.
_Avoid_: Free mode, creative mode
