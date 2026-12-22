# PROTOTYPE: the colours that carry a meaning (#320)

Question: which colour does each palette give to refusal, debt, announcement, new, selection, highlighted reference, links, disabled buttons, the Console and code, and which meanings also need a symbol? Three strategies (1 fixed colours in every palette, 2 colours tuned to each palette, 3 nearly monochrome: one red, the rest by accent and symbol) times three palettes, on the real career screen in form A. Throwaway code, never to be merged.

Run: `dotnet run --project src/RetroComputer.View -c Release`, then F7 changes the strategy, F8 the palette, F9 shows the symbols, F10 hides the messages. It opens a demonstration career in a temporary folder, never the player's saves; debt, "new", the part in hand and the highlighted part are forced on screen. `-- --shots <folder>` renders the images; each sheet here stacks strategies 1, 2 and 3, with symbols.

Found: a text already laid out keeps the colour it was drawn with, so changing palette live must ask the code editor to redraw.

Verdict: strategy 2, with symbols; the table of values is in the resolution of #320.
