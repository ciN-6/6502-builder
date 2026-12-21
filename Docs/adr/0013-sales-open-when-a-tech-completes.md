# Sales open when a tech completes

A tech lists the parts it unlocks, each at a grade: `"unlockedParts": [ { "part": "core.cable-8" }, { "part": "core.clock-module", "grade": "fast" } ]`, where leaving the grade out means the part's lowest. They go on sale in the Shop once the tech is **completed**, that is once a tech that follows it in the tech tree has unlocked. Its batch only hands out copies when it unlocks and puts nothing on sale. Every part has at least one grade, a part that declares none getting a single `standard` grade at its price, so what is unlocked and sold is always a part at a grade, and a better grade is unlocked like any part. Outside the Shop a part at any grade is still that part: parts to place count every grade, and a grade a mod drops does not turn copies into ghost parts.

The player first meets a part through the batch and the explanation of the tech that hands it out, and can buy more of it once they have moved on, so the Shop follows the tech tree one step behind.

## Considered options

- **Sales open when the tech unlocks**, as the game did: a part in a batch went on sale at once, and a better grade when its tech unlocked. Handing out and selling could not be told apart, so a tech could not sell a part without handing out copies, nor hand out copies of a part it did not want for sale yet.
- **Sales open when the tech succeeds**: a tech without a validation, such as the first ones of the core mod, never succeeds, so its parts would never go on sale.
- **Two lists, parts and better grades**: two ways to say the same thing, once every part has a grade.

## Consequences

- The last tech of a tree never completes, so what it unlocks only goes on sale once a mod adds a tech after it.
- A grade a tech unlocks for a part with no such grade is refused when the mod loads.
