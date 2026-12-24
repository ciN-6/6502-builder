# Breadboard

The board you build on. Chips, resistors and wires push into its holes with no soldering. The holes are joined under
the plastic by strips of metal: that is what makes a circuit.

## Strips and rails

- Each **column** has two **strips**, one above the centre groove and one below it. The holes of a strip are joined;
  the two strips of a column are not. A chip straddles the groove, so each of its pins gets a strip of its own.
- The four **rails**, two along each long edge, are long strips of 50 holes. The red one is for **+**, the blue one for
  **−**: you wire the supply to them, and every chip takes its power from them.

## Grades

| Grade | Holes in a strip | Power | Price |
|---|---|---|---|
| {core.breadboard.grade.standard.name} | 5 (rows a to e, f to j) | None: you wire a [power module](part:core.power-module) to its rails | {core.breadboard.grade.standard.price} |
| {core.breadboard.grade.powered.name} | 6 (rows a to f, g to l) | Its **+** rails are held at 5 V and its **−** rails at ground while the workbench is on | {core.breadboard.grade.powered.price} |

The powered breadboard is its own power supply, so it needs no power module: wire a chip's supply pins to its rails.
Its rails are marked `+5V` and `GND`, and it has no switch of its own: they are live as long as the workbench is on.
It is two rows taller, and a chip straddles its groove between rows f and g. Joining a **+** rail to a **−** rail
short-circuits the supply, on either grade. The powered breadboard goes on sale once you complete {core.hard-wired-nop.name},
by which time you will have wired a supply by hand.

Both count as a breadboard wherever a tech asks for one.

## What burns the supply

The supply of the powered breadboard is rated 1 A. Joining one of its **+** rails to a **−** rail of the same board, or
to the ground of another supply such as a [power module](part:core.power-module), short-circuits it: it then carries
3 A, and **burns out after half a second**. Meanwhile the chips on those rails lose their power, and none of them is
damaged. A burnt supply holds its rails at nothing any more: the board is an ordinary breadboard, still wired inside
as before, which a power module can power. It still counts as burnt out: it is marked, and lost when you remove it.
Two powered breadboards joined **+** to **+** and **−** to **−** are fine.
