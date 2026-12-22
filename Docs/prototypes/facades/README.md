# PROTOTYPE: faces, notices and the buy popup (#324)

Question: in the 8-bit retro look (form A), how are drawn the Arduino Mega's face and the Programmer's section of the Control panel, the notices (announcement, refusal, undo notice) and the popup that offers to buy a missing copy? One version of each, on the real career screen, in the three palettes. Throwaway code, never to be merged.

- **Faces follow the palette.** No colour of the real objects. The Arduino's pins are a grid of bare cells (light, then silkscreen name) under a title and its rule, the sketch in a second section on the well colour. The three levels differ by shape: filled square (high), hollow square (low), small dot (not read). The Programmer's section draws the ZIF socket in outline, its contacts as small squares, the chip as a framed block with its reference.
- **Notices are boxes where they are today**: announcement at the top centre, refusal in the centre, undo at the bottom centre; a 2 px frame and a background in the meaning's colour, the icon at the left. The announcement is clickable: the tech's name is underlined, a `►` follows, and the box is inverted under the pointer.
- **The popup is a 2 px frame with its title in the top line**, over a dimmed screen. The title is at 32 px; a long one wraps, its first line on the frame's line. Buttons in outline, Buy in accent, each with its key (Échap, Entrée). Refused: Buy greyed, the reason above with the `!` icon.

The panel detail is the variant kept in #323, "Traits".

Run: `dotnet run --project src/RetroComputer.View -c Release`, then F6 changes the scene (A: faces; B: popup; C: popup, buying refused), F8 the palette, F10 shows the three notices. It opens a demonstration career in a temporary folder, never the player's saves. `-- --shots <absolute folder>` renders the images; `planche.py` makes `planche.png` from the Atelier ones.

The Control panel is a mock with hard-coded content, the Programmer's two sections included (their buttons do nothing). The pins' levels are demonstration data, not the Arduino's reading. The popup is built from a hand-made `CopyNeeded`.

Found:
- A grade's name repeats the part's ("Module d'horloge", then "Module d'horloge, 10 Hz"), and the refusal reads "au grade Module d'horloge, 500 Hz": the texts of the core mod, not the drawing.
- The popup's title names the part a third time.
- In French the price is formatted as "$10,00".
- The French table of the core mod is still missing many keys; only those seen on these screens were added.

Verdict: accepted as it is, but for the popup's title: a short one ("Copie manquante") in the frame's top line, the full sentence under it in reading text. The rules are in the resolution of #324.
