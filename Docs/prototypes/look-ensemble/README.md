# PROTOTYPE: overall look (#313)

Question: what does a career's screen look like as a 1980s home computer? Four forms (A frames, B bars, C windows, D frames with tabs on each group) times three palettes (1 C64, 2 amber, 3 workshop), on the real career screen. Throwaway code, never to be merged.

Run: `dotnet run --project src/RetroComputer.View -c Release`, then F7 changes the form and F8 the palette. It opens a demonstration career in a temporary folder, never the player's saves. `-- --shots <folder>` renders the nine images.
