# 5 V power module

A small ready-made board that powers your build: it is the supply, so it has no power pin of its own. It costs
{core.power-module.price}.

## Pins

- [+5V](pin:core.power-module/1): drives +5 V.
- [GND](pin:core.power-module/2): drives the ground, 0 V.

The two pins are 100 mils apart, in one row. The board lies loose on the workbench or plugs into the
[breadboard](part:core.breadboard).

## Using it

Wire +5V to a **+** rail and GND to a **−** rail of the breadboard, then wire each chip to the rails. The workbench
must be switched on: the power LED of the board lights up while it powers the build.

Every chip that needs power takes it from these rails: the processor on [VDD](pin:core.w65c02s/8) and
[VSS](pin:core.w65c02s/21), the memory on [VCC](pin:core.at28c256/28) and [GND](pin:core.at28c256/14). A chip
whose power is not wired does not work, and its outputs let go.

## What burns it

The module is rated 1 A. Joining its +5V pin, directly or through a rail, to the ground of a supply (its own GND pin
included, or the **−** rails of a powered [breadboard](part:core.breadboard)) short-circuits it: it carries 3 A and
**burns out after half a second**, whichever supply it is wired against; both burn when both hold the line. Meanwhile
the chips on that line lose their power. A burnt module drives nothing and its LED goes out; it counts as burnt out, so
it is marked and lost when you remove it.
