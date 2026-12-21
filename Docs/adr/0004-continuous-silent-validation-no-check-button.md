# Continuous, silent validation instead of a check button per tech

A tech does not come with a button that tells the player "this works" or "this is wrong". It comes with **validations** that run continuously and are the only judge. A validation sends its inputs, if it has any, through a **part** it hands the player when needed (a chip, a drive, an Arduino); some have none and only watch a fixed program run. It reads the answers through interface parts only, never nets, wires or the inside of a chip. It runs live whenever the computer runs and its part is wired, with nothing to start, for as long as a tech still needs it (ADR-0014).

On the main build the judge is **silent**: a wrong answer simply does not count, the **trial** breaks and a new one starts, and the game speaks up only with good news: a tech has succeeded (all its success conditions are met, ADR-0014), or is unlocked. The player is not told "this is wrong" while they are still building. Silent means no pop-up and no screen listing what is wrong; the progress of the current trial is shown discreetly, and falling back to zero is the only sign that an answer did not count. Feedback comes in two places only:

- a **hint**, asked for by the player, free: first what the judge saw (what was sent, what was expected, what came back), then written pointers for the tech, each more precise than the last;
- the **customer's verdict** when an **order** is delivered: the first gaps between what was asked and what came back. Each failed delivery lowers the profit, never below zero.

Because the judge only sees the interface, it cannot name a cause: the rule "the symptom, never the cause" holds by construction.

## Considered options

- **A check button per tech, as in the JavaScript prototype** (`game/js/missions.js`): a tick for every small step. It holds the player's hand, interrupts them while they build, and the prototype's checks read the wiring (`ext('VDD') === 'vcc'`), which names the cause.
- **A one-off check per tech kept apart from the measuring**: two mechanisms doing the same thing, and a "checked" state the tech tree does not need, since techs unlock on another tech's success.
- **Reporting every wrong answer on the main build**: useful, but it nags; the hint gives the same facts when the player wants them.
- **Hiding the trial's progress as well**: purer silence, but the player cannot tell whether the build is answering at all; a counter that grows or starts over says no more than "not yet".
- **Ticking the numbered steps of an explanation as the game sees them done**: the player would see exactly where they are, but the game would have to read the wiring, and a step left unticked names the cause. The Instruction panel counts the **parts to place** instead: that a part is on the build says nothing of whether it is wired right.

## Consequences

- A tech is either locked or unlocked; there is no "checked" state. That it has succeeded is never lost and says nothing of the build as it is now. It unlocks when all of its unlock conditions are met (ADR-0003), and its prerequisites follow from the techs whose success it waits for and from the techs that unlock the parts it waits for.
- The first steps of the prototype (seat the CPU, power it, tie its inputs, add the clock) have no check of their own. Placing one of their parts may unlock the next tech, as a tutorial (ADR-0003), but whether they are right is judged only by the first validation, which succeeds once all of them are in place.
- The player only learns that everything is right when a trial completes, a record moves, or a tech succeeds or unlocks, so hints must be good enough to find the way. Once the tech has succeeded, the pointers already shown stay, but no judge looks at the build for it any more (ADR-0014).
- Validations, orders and hints share one machinery: inputs drawn from the **seed**, a judge reading interface parts in simulated time, and the gaps it saw. Replaying the same seed reproduces a failure exactly.
- Interface parts and validation classes become part of the modding contract.
