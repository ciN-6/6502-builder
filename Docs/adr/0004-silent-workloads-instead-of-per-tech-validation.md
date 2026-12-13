# Silent workloads instead of a validation per tech

There is no **validation** step. A tech does not come with a check that tells the player "this works" or "this is wrong"; it comes with **workloads**, and they are the only judge. A workload sends its inputs through a **part** it hands the player when needed (a chip, a drive, an Arduino) and reads the answers through interface parts only, never nets, wires or the inside of a chip. It runs live whenever the computer runs and its part is wired, with no button to start it.

On the main build the judge is **silent**: a wrong answer simply does not count, the measuring window starts again, and the game speaks up only to announce that a tech is unlocked. The player is not told "this is wrong" while they are still building. Feedback comes in two places only:

- a **hint**, asked for by the player, free: first what the judge saw (what was sent, what was expected, what came back), then written pointers for the tech, each more precise than the last;
- the **customer's verdict** when an **order** is delivered: the first gaps between what was asked and what came back. Each failed delivery lowers the profit, never below zero.

Because the judge only sees the interface, it cannot name a cause: the rule "the symptom, never the cause" holds by construction.

## Considered options

- **A validation per tech, as in the JavaScript prototype** (`game/js/missions.js`): a tick for every small step. It holds the player's hand, interrupts them while they build, and the prototype's checks read the wiring (`ext('VDD') === 'vcc'`), which names the cause.
- **Validation as a black box, kept separate from workloads**: two mechanisms doing the same thing, and a "validated" state the tech tree does not need, since techs unlock on records.
- **Reporting every wrong answer on the main build**: useful, but it nags; the hint gives the same facts when the player wants them.

## Consequences

- A tech is either locked or unlocked; there is no "validated" state. It unlocks when all of its record thresholds are met, and its prerequisites follow from the workloads those thresholds name.
- The first steps of the prototype (seat the CPU, power it, tie its inputs, add the clock) are no longer techs of their own: they are the explanation of one tech, whose first workload succeeds only once all of them are in place.
- The player only learns that everything is right when a record moves or a tech unlocks, so hints must be good enough to find the way.
- Workloads, orders and hints share one machinery: inputs drawn from the **seed**, a judge reading interface parts in simulated time, and the gaps it saw. Replaying the same seed reproduces a failure exactly.
- Interface parts and workload classes become part of the modding contract.
