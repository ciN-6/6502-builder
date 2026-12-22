# PROTOTYPE: icons and symbols (#321)

Question: are the icons characters of Unscii 16 or pixel drawings, and at what size? Three variants (1 characters, 2 a 16x16 drawing in pixels of 1, 3 an 8x8 drawing in pixels of 2, the grain of the frames) times three palettes, on the real career screen in form A. Throwaway code, never to be merged.

Run: `dotnet run --project src/RetroComputer.View -c Release`, then F7 changes the icons, F8 the palette, F10 hides the messages. It opens a demonstration career in a temporary folder, never the player's saves. `-- --shots <folder>` renders the images; `planches.py` makes the sheets, one per palette, variants 1, 2 and 3 from left to right at twice their size.

Found: Unscii 16 has no curved arrow, power symbol or fit-to-view corners, so variant 1 replaces them with straight arrows, a dot and a square.

Verdict: variant 3, big pixels, with the star, the triangles and the ticked box redrawn (`variante-3-avant-apres.png`); the rules are in the resolution of #321.
