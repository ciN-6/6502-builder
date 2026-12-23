# Bus contention: forced currents, absolute maximum ratings, thermal time constants

Research for ticket #374 (child of map #373). Researched on 2026-12-23.

Figures marked **published** are read from a manufacturer datasheet or application report (list under [Sources](#sources), cited as `[n]`). Figures marked **estimate** are computed here, with the formula and the assumptions; none of them is a manufacturer's figure. Nothing was measured on a real chip.

## Question

For the chips of the game (W65C02S, W65C22S, AT28C256, Alliance AS6C62256, 74HC00, 74HC1G00):

- What current flows when an output is forced to the opposite level, against another output or a supply rail?
- What are the absolute maximum ratings: current per output, power dissipation, junction temperature, tolerated short-circuit duration?
- What thermal time constant for each package?

## Short answer

- **No datasheet read here publishes a short-circuit current, a tolerated short-circuit duration or a thermal time constant.** The one near-exception is the W65C22S, whose table gives a 100 mA maximum for an output sourcing into 1.5 V.
- **The W65C22S has no current-limited outputs.** The current-limiting series resistors are on the **W65C22N** (and the old NMOS 6522), on PA and PB [2].
- Current limits are published for three chips only: 74HC00 ±25 mA, 74HC1G00 (onsemi) ±12.5 mA, AS6C62256 50 mA. WDC and Atmel publish none.
- One shorted HC output draws an estimated 40 mA, 0.2 W, which raises the die by about 12 °C. It exceeds the current rating, but it does not overheat the chip. Heat alone kills only when several outputs fight at once, such as an 8-bit bus. A game in which one conflict burns a chip relies on game values, as #291 already does for power supplies.
- Estimated package time constants: a few seconds (SOT-23-5), about 40 s (DIP-14), 3 to 5 minutes (DIP-28 and DIP-40). The die itself heats in under a second.

## Published figures

### Absolute maximum ratings

"None" means the datasheet has no such line.

| Chip | Supply | Current per output | Current through VCC or GND | Power | Junction temperature | Other temperature | Short-circuit duration |
|---|---|---|---|---|---|---|---|
| W65C02S [1] | -0.3 to 7.0 V | None | None | None | None | Storage -55 to 150 °C | None |
| W65C22S [2] | -0.3 to 7.0 V | None | None | None | None | Storage -55 to 150 °C | None |
| AT28C256 [3] | Inputs -0.6 to 6.25 V, outputs -0.6 V to VCC + 0.6 V | None | None | None | None | Under bias -55 to 125 °C | None |
| AS6C62256 [4] | -0.5 to 7.0 V (any terminal) | 50 mA ("DC output current") | None | 1 W | None | Operating 0 to 70 °C (C) or -40 to 85 °C (I) | None |
| SN74HC00 [5] | -0.5 to 7 V | ±25 mA (output between 0 V and VCC) | ±50 mA | None | 150 °C | Storage -65 to 150 °C | None |
| MC74HC1G00 [6] | -0.5 to 6.5 V | ±12.5 mA | ±25 mA | 332 mW (SC-88A), 390 mW (SC-74A), still air at 85 °C | 150 °C | Storage -65 to 150 °C | None |

- TI and onsemi also allow ±20 mA of clamp current per input or output (voltage beyond the rails); that is not contention.
- TI states that exposure to the absolute maximum conditions "for extended periods" may affect reliability [5]. No datasheet says how long an excess is survived.
- The game's 74HC1G00 pinout follows Nexperia's datasheet. Nexperia's site refused the automated fetch, so the figures here are **onsemi's** MC74HC1G00 [6]; Nexperia's may differ.

### Guaranteed drive (what the datasheets say about output strength)

These are **minimum** currents at a small voltage drop, at VCC = 4.5 to 5 V, unless said otherwise. A real output is usually stronger, and a short draws more than any of these.

| Chip | High output | Low output |
|---|---|---|
| W65C02S [1] | at least 0.7 mA at VDD - 0.4 V | at least 1.6 mA at 0.4 V |
| W65C22S [2] | at least 3.2 mA at VDD - 0.4 V; at 1.5 V, min 3.0 mA and **max 100 mA** | at least 3.2 mA at 0.4 V |
| AT28C256 [3] | 2.4 V or more at 0.4 mA | 0.45 V or less at 2.1 mA |
| AS6C62256 [4] | 2.4 V or more at 1 mA (typ. 3.0 V) | 0.4 V or less at 2 mA |
| SN74HC00 [5] (25 °C) | 3.98 V or more (typ. 4.3 V) at 4 mA | 0.26 V or less (typ. 0.17 V) at 4 mA |
| MC74HC1G00 [6] (25 °C) | 4.18 V or more (typ. 4.31 V) at 2 mA | 0.26 V or less (typ. 0.17 V) at 2 mA |

For HC, TI's application report derives an output resistance of about 50 Ω from the typical values [7].

### The W65C22S and current limiting

The ticket says the W65C22S has current-limited outputs on some ports. The WDC datasheet says the opposite [2]:

- Section 5.4: the W65C22S output pins have no current limiting and can over-drive the circuits connected to them; the NMOS 6522 and the **W65C22N** have current-limiting resistors in series with the PB and PA outputs.
- Note (2) of table 4-2b: PAx and PBx are high drive; use external current-limiting resistors with the W65C22S.
- Section 3 (PB): the W65C22S has no current-limiting resistors, the W65C22N has them.

The resistor value of the W65C22N is not given in the text of the datasheet (its buffer schematics are drawings, not read here). The W65C22N table guarantees at least 3 mA sourced by PB at 1.5 V.

The 100 mA maximum in the S table is extracted from a table whose layout does not survive text extraction; the row reads "Output High Current (Sourcing) Voh=1.5V, Direct Transistor Drive, all outputs, -3.0 / -100.0 (2)" at 5 V, and -10, -7, -5, -4 mA maxima at lower supplies, the latter marked as estimated by WDC.

## Estimate: current in a conflict at 5 V

**Method.** A MOSFET output is a resistor near its rail and saturates further away. With R the on-resistance near the rail, a long-channel transistor saturates at about I = (VCC - Vt) / (2 R). The linear figure VCC / R is an upper bound. Vt = 1 V is assumed.

- **74HC00:** R = 50 Ω [7] gives I = 4 / 100 = **40 mA** (linear bound 100 mA).
- **74HC1G00:** R = 0.17 V / 2 mA = 85 Ω (typical VOL) gives I = 4 / 170 = **24 mA** (bound 59 mA).
- **W65C22S:** only bounds are published. Sourcing into a low level: anywhere from 3 to 100 mA [2]. Taken as **50 mA**, the middle, for want of anything better.
- **W65C02S, AT28C256, AS6C62256:** the guaranteed minimums give R at most 250 to 570 Ω, hence only a floor of a few mA. Real values are not published. Taken as **20 mA**, a guess that these outputs are weaker than HC; the uncertainty is at least a factor of two either way.

| Output of | Assumed short current | Against its own limit |
|---|---|---|
| 74HC00 | 40 mA | 1.6 × 25 mA |
| 74HC1G00 | 24 mA | 1.9 × 12.5 mA |
| W65C22S | 50 mA | no limit published |
| W65C02S, AT28C256 | 20 mA | no limit published |
| AS6C62256 | 20 mA | 0.4 × 50 mA |

**Against a rail**, the whole 5 V is across the chip: P = 5 V × I, all in that chip.

**Between two outputs**, the high-side and low-side transistors are in series. The current is close to the **smaller** of the two short currents (less if they are similar, since neither then has the full 5 V), and the power 5 V × I is **shared** between the two chips in proportion to the voltage across each: about half each for equal outputs, mostly on the weaker one otherwise.

## Thermal: resistance and time constant

### Thermal resistance, junction to ambient

Published: SN74HC00 in PDIP-14, **57.5 °C/W** [5]; MC74HC1G00, **377 °C/W** (SC-88A) and **320 °C/W** (SC-74A) on a minimum-pad board [6]. WDC, Atmel and Alliance publish none in the datasheets read; for their DIPs, 55 °C/W (DIP-28) and 50 °C/W (DIP-40) are **assumed** here, a little under and near TI's DIP-14. A breadboard with no copper is probably worse than a test board.

### Time constant (estimate)

No manufacturer publishes one. Lumped estimate: τ = C × θJA, with C = body volume × 1.8 J/(cm³·K) (mould compound of about 2 g/cm³ and 0.9 J/(g·K), assumed; leads, lead frame and breadboard ignored).

| Package | Body (mm) | C (J/K) | θJA (°C/W) | τ | Range to expect |
|---|---|---|---|---|---|
| SOT-23-5 / SC-74A (74HC1G00) | 3.0 × 1.5 × 0.95 [6] | 0.008 | 320 | 2.5 s | 1 to 10 s |
| PDIP-14 (74HC00) | 19.3 × 6.4 [5] × 3.3 (assumed) | 0.73 | 57.5 | 40 s | 30 to 100 s |
| PDIP-28 600 mil (AT28C256, AS6C62256) | 37 × 13.7 [3] × 3.9 (assumed; AS6C62256 taken as the same) | 3.6 | 55 | 3 min | 2 to 5 min |
| PDIP-40 600 mil (W65C02S, W65C22S) | 52 × 13.8 × 3.9 (assumed, JEDEC MS-011 outline) | 5.0 | 50 | 4 min | 3 to 7 min |

The game puts the 74HC1G00 on a DIP adapter; the chip on it is still the SOT package, and the adapter adds some mass and cooling.

This is the slow time constant, that of the package. The die alone (about 2 × 2 × 0.3 mm of silicon, 2 mJ/K, assumed) follows within about 0.1 s through the first few tens of °C/W, then creeps up with the package. A single thermal node per part, as `Docs/architecture.md` plans, can only have one of the two.

### What a conflict really does

Die temperature rise in steady state, ΔT = P × θJA (estimate):

| Case | Power in the chip | Rise |
|---|---|---|
| One 74HC00 output shorted to a rail | 0.2 W | 12 °C |
| Four 74HC00 outputs shorted | 0.8 W (80 mA to 160 mA through VCC or GND, over the 50 mA limit) | 46 °C |
| One 74HC1G00 output shorted | 0.12 W | 38 °C |
| One W65C22S pin shorted | 0.25 W | 13 °C |
| Eight W65C22S pins shorted | 2 W | 100 °C |
| Eight-bit fight between two 20 mA chips, per chip | 0.4 W | 22 °C |

From a 25 °C room, only the eight-pin W65C22S case comes near 150 °C (and passes it at the 100 mA bound, 4 W). So the datasheets support "a chip over its ratings, with a life shortened by an unknown amount", not "a chip that dies of heat after N seconds". The time to failure in the game has to be a game value. The orders of magnitude it can lean on: the more outputs in conflict, the more heat; and the small HC packages heat in seconds to a minute, the large DIPs in minutes.

Latch-up, bond-wire or metal failure could destroy a real chip faster than heat; none of these datasheets gives figures for them under contention (onsemi only rates latch-up at ±100 mA [6]).

## Not found

- Short-circuit current and short-circuit duration, for all six chips.
- Output current, power and junction temperature ratings for W65C02S, W65C22S and AT28C256.
- Thermal resistance for the WDC, Atmel and Alliance parts, and thermal time constants for all.
- The value of the W65C22N's series resistors.
- Nexperia's 74HC1G00 ratings (fetch refused).

## Sources

1. Western Design Center, *W65C02S Microprocessor* datasheet, April 8, 2022, tables 6-1 and 6-2. <https://www.westerndesigncenter.com/wdc/documentation/w65c02s.pdf>
2. Western Design Center, *W65C22 Versatile Interface Adapter* datasheet, September 13, 2010, section 3, tables 4-1, 4-2a, 4-2b, section 5.4. <https://www.westerndesigncenter.com/wdc/documentation/w65c22.pdf>
3. Atmel (Microchip), *AT28C256* datasheet, 0006M-PEEPR-12/09, sections 7, 8 and 28P6 drawing. <https://ww1.microchip.com/downloads/en/DeviceDoc/doc0006.pdf>
4. Alliance Memory, *AS6C62256* datasheet, version 1.2, March 23, 2016. <https://www.alliancememory.com/wp-content/uploads/AS6C62256-23-March-2016-rev1.2.pdf>
5. Texas Instruments, *SN74HC00, SN54HC00* datasheet, SCLS181H, revised August 2021, sections 6.1, 6.4, 6.5. <https://www.ti.com/lit/ds/symlink/sn74hc00.pdf>
6. onsemi, *MC74HC1G00* datasheet, MC74HC1G00/D Rev. 18, March 2024. <https://www.onsemi.com/pdf/datasheet/mc74hc1g00-d.pdf>
7. Texas Instruments, *High-Speed CMOS (HCMOS) design considerations*, application report SCLA007A, September 2002, "Driving-Gate Output Model" and input/output circuits. <https://www.ti.com/lit/pdf/scla007>
