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

**Part**:
Anything the player places in the build: a chip, a resistor, an LED, a button, a wire, an off-board module. A part can burn out when it is pushed past its limits, and then stops working until it is replaced.
_Avoid_: Component, item, piece

**Net**:
A set of points in the build joined by bare metal (breadboard strips, rails, wires), which are therefore always at the same level. A resistor or an LED joins two different nets; it does not merge them.
_Avoid_: Node, wire, connection

**Simulation speed**:
How much simulated time passes for each real second; research raises it. Distinct from the build's clock frequency, which is a property of the circuit.
_Avoid_: Clock speed, game speed

**Money**:
What replacing a burnt-out part costs. It is bought with research and can never be turned back into research.
_Avoid_: Credits, coins, gold

**Sandbox**:
A secondary build where the player experiments with the techs already unlocked; it produces no research, and builds can be copied between it and the main build.
_Avoid_: Free mode, creative mode
