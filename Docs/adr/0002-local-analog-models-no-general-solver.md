# Local analog models and compile-time parasitics, with no general circuit solver

The simulation stays event-driven and logic-first; there is no general circuit solver.

**Analog nets.** A net becomes analog when it touches a part that only makes sense in volts: a capacitor, diode, LED, transistor, potentiometer, or a chip pin typed as analog. Each analog net is a single node. Its voltage relaxes exponentially, with no time step, and the model computes it in closed form, so it can schedule an event at the exact moment the voltage crosses a pin's threshold. Neighbouring analog nets see each other as sources held at their last value. This is exact for one-way chains, which covers every circuit in the scenarios, and approximate but stable for loops.

**Parasitics.** Wire and trace parasitics still matter for teaching: ringing on long wires, ground bounce, why decoupling capacitors sit close to the chip, why PCBs have ground planes. So each logic net also gets one lumped RLC. L comes from the path of its conductors, C from pin and conductor capacitance, R from the output resistance of whatever drives it. Because logic edges are always full-swing steps, each driver's edge shape is computed once, when the circuit is compiled. Only nets whose ringing or bounce actually crosses an input threshold produce extra events. Those glitches have a real logic effect, calibrated on physical values. A test replays the scenario layouts to prove that sensible wiring never fails, so this never becomes a forced failure.

## Considered options

- **A general solver (SPICE-like nodal analysis with a time step)**: accurate for any topology, but it would turn a 1 MHz event-driven simulation into a numerical integrator, cost real time at every step, and make determinism and modding harder.
- **A catalogue of recognised topologies** (divider, RC + diode, NPN inverter…): it says nothing useful when a player builds something the catalogue does not know.
- **A small linear solver per cluster of analog nets**: more accurate for loops, but it is a solver all the same, and no scenario needs it.
- **Parasitics shown on the oscilloscope only**: simpler, but then wire layout and decoupling would teach nothing.

## Consequences

- Effects the model cannot express are left out on purpose, not forgotten:
  - capacitors in series between two non-rail nets (the discrete charge pump; the MAX232's pump is internal to the chip);
  - the dynamics of a real inductor (a coil acts as its DC resistance);
  - crosstalk between neighbouring wires;
  - transmission-line effects (stubs, reflections).
- The power rails are ideal in DC. The only departure is ground bounce, which is transient and local to one chip.
- The public modding contract gains:
  - analog elements: per terminal, a (conductance, equivalent voltage) pair that holds until the element's next regime change;
  - conductor kinds: a formula for L and C from geometry;
  - thermal parts: a heatsink mounted on a part, a fan with an area of effect;
  - two chip-context queries: the voltage on one of the chip's analog pins, and the passive parts wired directly between two of its pins.
- A wire in the build is a path of points placed by the player, because its length and its distance to the nearest ground set its inductance.

Decided in [Modèles analogiques locaux](https://github.com/ciN-6/6502-builder/issues/8).

## Amendment: resistive analog nets settle within one instant

The first analog slice (the LCD's contrast, the potentiometer and the LEDs) has no capacitor, so nothing relaxes over time. Held at their last value, neighbouring analog nets would give a wrong voltage as soon as two of them are joined by a resistor, such as a fixed resistor between a potentiometer's wiper and the LCD's V0. So the single-node computation is repeated over the linked analog nets, at the same simulated instant, until their voltages settle, with a fixed limit on the number of passes. It runs only when a source or a knob changes and allocates nothing. It is still one node at a time, not a matrix solver.

Chip outputs have an internal resistance, declared in the part's data, so that the current through an LED wired straight to one stays plausible. To digital chips a strong output is still a clean 0 or 1, loaded or not.

Decided in [Contraste et potentiomètre : première tranche analogique](https://github.com/ciN-6/6502-builder/issues/244).

## Amendment: excess current burns out one element, with no cooling yet

The first parts to burn out are an LED, a backlight and a resistor left with too much current. The thermal node per part planned for chips would need a heat capacity and a cooling rate for each, before any scenario uses them. So until M3 an element only declares a maximum current. Above it an overload builds up by (current ÷ limit − 1) per simulated second, and the element burns out at 1.

The overload never goes down while the power is on. Letting it recover is truer to physics, but an LED without its resistor could then survive while the program blinks it and burn out once the clock stops, which would look random to the player and teach that the resistor is optional. The cost is that brief pulses above the limit, which a real LED survives, wear it out here too; no scenario needs them. M3's heat model reviews this.

Only the element that passed its limit opens, not the whole part: an LCD whose backlight burnt still shows its text, as the real one does.

Decided in [Première Part qui grille : le rétroéclairage sans résistance](https://github.com/ciN-6/6502-builder/issues/253).
