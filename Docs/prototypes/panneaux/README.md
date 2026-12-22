# PROTOTYPE: the detail of the panels (#323)

Question: inside the frame of a Tab group (form A, #313), how are a panel's subparts, list rows, fields, scroll bars, tables, Active panel and Console button drawn? Three variants times the three palettes, on the real career screen, with the meaning colours (#320) and the icons in big pixels (#321). Throwaway code, never to be merged.

- **1 Traits** (quiet): no frame inside a panel. A title and a 2 px rule; flat rows; fields with a bottom line; an 8 px bare thumb; table headers over a rule; the Active panel's frame and title in accent; the Console button in the frame's top line.
- **2 Cadres** (nested frames): each subpart framed with its name in the top line, each item a card; framed fields; a 16 px framed scroll bar with a button at each end; full table grids; the Active panel's title inverted; the Console button in a row under the text.
- **3 Listing**: inverted bands for subheadings; one line per item with dotted leaders, inverted on hover; fields with no line and a `>` prompt; a 12 px scroll bar over a checkerboard; alternate table rows; the Active panel's frame in accent and a `►` before its title; the Console button in a row above the text.

Run: `dotnet run --project src/RetroComputer.View -c Release`, then F6 changes the scene, F7 the variant, F8 the palette, F10 shows the forced messages. It opens a demonstration career in a temporary folder, never the player's saves. `-- --shots <folder>` renders the images (`<variant>-<scene>-<palette>.png`); `planches.py` makes the sheets of each Drawer, variants 1, 2 and 3 at their own size (`planche-gauche`, `-droite`, `-bas`; `-b` for scene B).

The Control panel is a mock with hard-coded content: switch, position list, two held buttons, knob (a dial, a dial with 11 ticks, or 20 blocks).

Found:
- Avalonia 12: a style whose selector has no class or pseudo-class loses to a `TemplateBinding`. Every selector meant to redraw a template part needs one.
- A template that keeps the part names of the theme (`PART_ContentPresenter`) still receives the theme's state styles.
- Nested frames cost width: at 440 px, the opcode table and the Calculator's headers only just fit in variant 2.
- The panels' outer `ScrollViewer` let a panel grow sideways without bound, so long lines never wrapped; here it no longer scrolls sideways.
- `TextBox` has a caret colour but no caret width: no block caret in variant 3.
- The French table of the core mod is missing many keys, so part of the screen is in English.

Verdict: variant 1, Traits, as it is, with nothing taken from 2 or 3; the rules are in the resolution of #323.
