# 6502 Builder

An educational game where the player builds a 6502 computer on a breadboard and programs it, advancing through a tech tree. `Docs/scenarios.md` is the source material for what there is to learn and build.

## Language

**Build**:
The player's computer as placed on the bench: parts, wires, and the contents of programmable chips. There is one continuous build that grows as the game advances.
_Avoid_: Circuit, project, save

**Validation**:
A continuous check the game runs on the build whenever it is running, such as a stream of small transactions to handle fast or a large volume of data to process. It supplies the inputs, always through a part such as a chip, a drive or an Arduino, which the validation hands the player when needed, and knows a correct answer when it sees one. On the main build it judges silently: a wrong answer simply does not count, and the game only speaks up to announce that a tech is unlocked.
_Avoid_: Workload, mission, objective, job, test

**Work unit**:
One correct answer the build gives to a validation.
_Avoid_: Point, task

**Streak**:
A run of work units in a row, of a length the validation sets, over which its metrics are taken. A wrong answer, a missing answer or a change to the build breaks it and a new one starts; the simulation itself goes on untouched. A record only counts from a complete streak.
_Avoid_: Window, batch, packet

**Metric**:
A measure of how efficiently a part of the build handles a validation, taken over simulated time: work units per second, latency of a transaction, cycles per work unit, energy lost per work unit. It measures the circuit and the program, not the computer the game runs on.
_Avoid_: Score, stat

**Record**:
The best value a metric has reached. Records only rise when the build or its program gets better; leaving the game running earns nothing.
_Avoid_: High score, high-water mark, research

**Tech**:
One node of the tech tree that the player unlocks when a record reaches its threshold; it carries the explanation of what to build or program next, and the validations that show whether it works.
_Avoid_: Mission, objective, step, stage

**Tech tree**:
The graph of techs and their prerequisites; it is the only way the game advances.
_Avoid_: Campaign, stages, levels

**Hint**:
Advice the player asks for, free and only on request, when a validation does not succeed: first what the game saw (what was sent, what was expected, what came back), then written pointers for the tech, each more precise than the last.
_Avoid_: Tip, help, clue

**Seed**:
The number the game draws a validation's inputs and the build's noise from; the same seed gives exactly the same run, so the player can replay one to find a bug. Each power-up takes a new one.
_Avoid_: Random seed, graine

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
A customer's request for one or more products, such as a display that shows a given message or a logger that reads a sensor at a given rate, with a price. It is checked by running its validation on the product at delivery: the customer gives a verdict and explains the gaps between what was asked and what came back, never the cause. Each failed delivery lowers the profit, never below zero. It never expires and can be dropped at no cost.
_Avoid_: Mission, quest, contract

**Money**:
What parts cost: those put into a product and those that replace a burnt-out part. Customers pay it for orders; it can go negative, so the player is never stuck, and the next payment clears the debt first.
_Avoid_: Credits, coins, gold

**Sandbox**:
A secondary build where the player experiments for free with the techs already unlocked; it sets no records and takes no orders, and builds can be copied between it and the main build.
_Avoid_: Free mode, creative mode
