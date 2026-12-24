# 8×2 LCD

A small character display: two rows of 8 characters, each a grid of 5 × 8 dots, behind a yellow-green backlight. It follows
the Newhaven NHD-0208BZ-FL-YBW and is driven by an ST7066U controller, a cousin of the classic HD44780, the very one of the
[8×1 LCD](part:core.lcd-8x1): a program written for the 8×1 runs on it as it is, on the same wires. It costs
{core.lcd-8x2.price}. You write it byte by byte on eight data lines, and it remembers what it shows.

The board measures 58 × 32 mm. Its connector is a 2 × 7 header of holes on the left of the screen: it is a **remote
connector** you wire to like the Arduino's, not pins to push into a breadboard. The backlight has two pads of its own at the
right edge of the board, named **A** and **K** on it. The other pins are not named on the board; here they are.

## Pins

| Pin | Name | What it is |
|---|---|---|
| [1](pin:core.lcd-8x2/1) | VSS | Ground |
| [2](pin:core.lcd-8x2/2) | VDD | +5 V |
| [3](pin:core.lcd-8x2/3) | V0 | Contrast: see below |
| [4](pin:core.lcd-8x2/4) | RS | 0: an instruction. 1: a character |
| [5](pin:core.lcd-8x2/5) | R/W | 0: you write. 1: you read |
| [6](pin:core.lcd-8x2/6) | E | Enable: the pulse that makes it take the byte |
| [7](pin:core.lcd-8x2/7) to [14](pin:core.lcd-8x2/14) | DB0 to DB7 | The data byte |
| [15](pin:core.lcd-8x2/15) | A | Backlight anode: the current comes in here |
| [16](pin:core.lcd-8x2/16) | K | Backlight cathode: the current goes out here |

A line you leave unwired reads high on RS, R/W and DB0 to DB7. E is held low: forget its wire and the display simply does
nothing.

## Talking to it

The display takes a byte on the **falling edge of E**. Put RS and R/W where you want them, the byte on DB0 to DB7, raise E
and bring it down again. With R/W high, the byte comes out of the display while E is high: with RS low it is the busy flag
on DB7 and the address counter on DB6 to DB0; with RS high, the byte of memory at the address counter.

## 4-bit mode

After a function set with DL = 0, only DB4 to DB7 are used. A byte takes two pulses of E, the high four bits first. The
first pulse after a function set is always a high half, and a pulse the display ignores (because it is busy) takes its half
with it: the two halves would no longer match, so wait for the busy flag between bytes.

## How long it takes

| What | Busy for |
|---|---|
| Power-up | 40 ms. Nothing is taken before |
| Clear display, return home | 1.52 ms |
| Anything else: an instruction, a character written or read | 37 µs |

While it is busy, the **busy flag** (DB7 when you read with RS low) is 1, and a byte you write is lost, whole, with no
message. Reading memory while busy gives `$FF` and moves nothing.

## Instructions

RS = 0. The first line whose high bits match is the instruction; the lower bits are its options.

| Code | Instruction | Options |
|---|---|---|
| `$01` | Clear display | Fills the memory with spaces, address 0, increment |
| `$02` | Return home | Address 0, display back to its first position |
| `$04`+ | Entry mode | `I/D` (bit 1): 1 moves the address up after each byte, 0 down. `S` (bit 0): 1 shifts the display with each character written |
| `$08`+ | Display control | `D` (bit 2): display on. `C` (bit 1): underline cursor. `B` (bit 0): blinking cell |
| `$10`+ | Cursor or display shift | `S/C` (bit 3): 1 shifts the display, 0 moves the cursor. `R/L` (bit 2): 1 right, 0 left |
| `$20`+ | Function set | `DL` (bit 4): 1 is 8 bits, 0 is 4 bits. `N` (bit 3): 1 is two lines, 0 one. `F` (bit 2): 5 × 11 font, accepted and drawn as 5 × 8 |
| `$40`+ | Set CGRAM address | Low 6 bits: the address in CGRAM |
| `$80`+ | Set DDRAM address | Low 7 bits: the address in display memory |

After power-up the display is off, cleared, 8 bits, one line, increment, no shift. Its first instruction must come after the
40 ms: a good start is `$30` (8 bits, one line), `$0C` (display on) and `$06` (increment), then `$01`. For both rows use
`$38` (8 bits, two lines) in place of `$30`.

## Memory

The display keeps 80 characters in **DDRAM**. What a character code means is in
the table of the character ROM, and the 8 first codes (`$00` to `$07`, also read at `$08` to `$0F`) are yours, in CGRAM.
The cells of the screen show 8 consecutive characters of each line, starting at the display's position (0 until you shift
it).

| N | DDRAM address | What it holds |
|---|---|---|
| 0 | `$00` to `$4F` | One line of 80 characters. The screen shows 8 of them, on its first row; the second row stays empty |
| 1 | `$00` to `$27` | The first line, 40 characters: the first row shows 8 of them |
| 1 | `$40` to `$67` | The second line, 40 characters: the second row shows 8 of them |

With N = 1 the address counter goes from one line to the other: after `$27` comes `$40`, after `$67` comes `$00`, and
the reverse when it moves down. `$C0` (set the address to `$40`) places what follows on the second row. With N = 0
(`$30`) the second row stays blank, whatever you write. An address with no memory behind it reads `$FF` and takes no
write. Shifting the display slides both rows along their lines together, and `Return home` brings them back.

The cursor lives at the address counter. If the counter is outside the cells shown, no cursor is drawn.

## Your own characters: CGRAM

CGRAM holds 8 characters of 8 rows each, 5 dots a row (bits 4 to 0, bit 4 the leftmost dot), 64 bytes. Set the address with
`$40`, then write the 8 rows of the first character, then the 8 rows of the next. A byte written in CGRAM keeps its 5 low
bits only. Write the character code `$00` to `$07` to DDRAM to show it. When the display comes up, CGRAM holds noise, not
zeros: draw your characters before you use them.

The character ROM holds the printable ASCII block `$20` to `$7F`, with the yen sign at `$5C` and arrows at `$7E` and `$7F`.
The block from `$A0` (katakana, Greek letters and symbols of the real chip) is not drawn in this version: those codes show as
a blank cell.

## Contrast

The pin [V0](pin:core.lcd-8x2/3) sets the contrast, which is the voltage **VDD − V0**. Inside the module V0 is joined to VDD
by a ladder of 11 kΩ: left in the air, V0 sits at 5 V, the contrast is 0 and the screen is blank. Pull V0 down toward the
ground and the contrast rises.

| VDD − V0 | What you see |
|---|---|
| 3.8 V or less | Nothing |
| 4.2 V | Pale but legible |
| 4.4 V | Ideal |
| 4.6 V | The cells that are off start to show |
| 5.0 V | Dark rectangles, on the lines the display scans |

Between these marks the screen goes smoothly from one look to the next. A display that is off, or has not been
initialised yet, shows only the rectangles of the first row at the highest contrasts: turning the knob already changes the
screen before any program runs.

With the [potentiometer](part:core.potentiometer-10k):

- **Two wires**: pin 1 to ground, the wiper (pin 2) to V0, pin 3 left alone. The contrast is 5 V with the knob at 0 and falls
  as you turn it. Readable (4.2 V to 4.6 V) only between about 27° and 58°: a range of 31°.
- **Three wires**: pin 1 to ground, pin 3 to +5 V, the wiper to V0. The ladder weighs on the wiper, and the readable range
  shrinks to about 14°, from 13° to 26°. It is finer, but harder to find.

Its dots come in 150 ms and go in 200 ms: a quick change leaves a trace for a moment, which is the screen's, not your
program's.

## Backlight

Behind the glass, a yellow-green backlight, fed by its own two pads, [A](pin:core.lcd-8x2/15) and
[K](pin:core.lcd-8x2/16). It is a diode: current goes from A to K, and nothing goes the other way round. It conducts from
**3.8 V**, with 5 Ω inside. The data sheet asks for 60 mA and states a maximum of 90 mA. **The module has no resistor for
it**: you add one in series, or you burn it.

| What you wire | Current | What you see |
|---|---|---|
| Nothing | 0 | Dull olive glass, the text still readable |
| 5 V, then 220 Ω ([resistor](part:core.resistor-220)), to ground | about 5 mA | The glass barely lighter |
| 5 V, then 15 Ω ([resistor](part:core.resistor-15)), to ground | about 60 mA | Bright yellow-green, with a slight halo |
| 5 V to A, K to ground, nothing between | 240 mA | Almost white, a wide halo: it is burning |
| The other way round | 0 | Nothing |

Over 90 mA the backlight overloads: the further over, the faster. At 240 mA it burns out after 0.6 s. First comes a puff of
smoke, then the announcement. A burnt backlight stays burnt until you replace the module: the glass goes back to its dull
olive and a **dark stain** stays at the right edge of the screen, on the side of A and K. It hides none of the text. Only
the backlight died: the display keeps what it shows, goes on obeying your program, and stays readable, unlit.
