# PROTOTYPE: main menu (#322)

Question: what does the main menu look like in form A and the three palettes: title, places, light scan lines or not, and where does the player pick the palette? Three variants (1 the start-up screen of a home computer, 2 form A's frames, 3 the title on a chip) on the real main menu. Throwaway code, never to be merged.

Run: `dotnet run --project src/RetroComputer.View -c Release`, then F7 moves the careers below the menu or to a page of their own, F8 the palette, F9 the scan lines. The careers listed are demonstrations in a temporary folder, never the player's saves; "Continuer" opens one, whose top bar has a palette button to try. The full screen button only shows its place (#314). `-- --shots <folder>` renders the images; `planches.py` makes the sheets.

First round (the commit before this text): variants 1, 2 and 3, images `menu-*`, `petit-*`. The author kept variant 1, without its border, and asked for an Options page in the same layout.

Second round: images `tour2-*`. `MENU_ONLY=1` with `--shots` skips the career images.
