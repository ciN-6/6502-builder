# 6502 Builder

An educational game where the player builds a 6502 computer on a breadboard and programs it, advancing through a tech tree. `Docs/scenarios.md` is the source material for what there is to learn and build.

## Language

**Build**:
The player's computer as placed on the bench: parts, wires, and the contents of programmable chips. There is one continuous build that grows as the game advances.
_Avoid_: Circuit, project, save

**Workload**:
A task the game sets the build, such as a stream of small transactions to handle fast or a large volume of data to process; the game supplies the inputs and knows a correct answer when it sees one.
_Avoid_: Mission, objective, job

**Work unit**:
One correct answer the build gives to a workload.
_Avoid_: Point, task

**Metric**:
A measure of how efficiently a part of the build handles a workload, taken over simulated time: work units per second, latency of a transaction, cycles per work unit, energy lost per work unit. It measures the circuit and the program, not the computer the game runs on.
_Avoid_: Score, stat

**Record**:
The best value a metric has reached. Records only rise when the build or its program gets better; leaving the game running earns nothing.
_Avoid_: High score, high-water mark, research

**Tech**:
One node of the tech tree that the player unlocks when a record reaches its threshold; it carries the explanation of what to build or program next.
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
How much simulated time passes for each real second; it only changes how long the player waits, never the metrics. Distinct from the build's clock frequency, which is a property of the circuit.
_Avoid_: Clock speed, game speed

**Workbench**:
A surface where the player places parts. The main build has one, the sandbox has one, and each product in progress has its own. Only the workbench on screen is simulated.
_Avoid_: Bench, board, slot

**Product**:
What the player builds on a workbench to fill an order. It is delivered to the customer and leaves with its parts. On a breadboard each copy is wired again by hand; a printed circuit board lets a design be duplicated.
_Avoid_: Item, copy, build

**Customer**:
Someone who asks the player for a product built with techs already unlocked, and pays for it once it works.
_Avoid_: Client, NPC

**Order**:
A customer's request for one or more products, such as a display that shows a given message or a logger that reads a sensor at a given rate, with a price. It is checked like a validation: when it fails, the customer describes the symptom, never the cause. It never expires and can be dropped at no cost.
_Avoid_: Mission, quest, contract

**Money**:
What parts cost: those put into a product and those that replace a burnt-out part. Customers pay it for orders; it can go negative, so the player is never stuck, and the next payment clears the debt first.
_Avoid_: Credits, coins, gold

**Sandbox**:
A secondary build where the player experiments for free with the techs already unlocked; it sets no records and takes no orders, and builds can be copied between it and the main build.
_Avoid_: Free mode, creative mode
