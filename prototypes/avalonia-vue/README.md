# PROTOTYPE jetable : la vue en Avalonia

Répond au ticket [Godot ou Avalonia pour la vue](https://github.com/ciN-6/6502-builder/issues/35).
Vit seulement sur la branche `prototype/avalonia-vue` (partie de `prototype/frontiere-vue-logique`, dont il réutilise le cœur) ;
rien ici ne va dans `main`.

```powershell
.\prototypes\avalonia-vue\run.ps1
```

```powershell
.\prototypes\avalonia-vue\run.ps1 --locale=fr --speed=1000000 --stats
```

- `view/` : la vue, une bibliothèque partagée par le bureau, le navigateur et les tests.
  `Layers.cs` dessine par `Render(DrawingContext)` (plaque, Build, état électrique, fumée) ; `MainView.axaml` est le Desktop (vrais contrôles).
- `desktop/`, `browser/`, `tests/` : trois hôtes de la même vue.
- Le cœur est celui de `../frontiere-vue-logique/core/`, avec deux ajouts : un mode **coopératif** sans thread (`Simulator(seed, threaded: false)` + `Pump`), et les courts-circuits qui survivent à une recompilation.

Mêmes trois canaux que la version Godot. Un instantané est demandé à chaque image par `TopLevel.RequestAnimationFrame`.

## Mesures (Windows 11, 16 cœurs, Release)

| | Avalonia | Godot (ticket Frontière vue / logique) |
|---|---|---|
| Images/s, instantanés/s | 60 / 60 | 60 / 60 |
| Rendu de l'état électrique | 5 à 30 µs par image | non comparé |
| 1 MHz visé | 1,00 MHz atteint, LED en moyenne de cycle | idem |
| Débit brut de la simulation naïve | 3,27 M cycles/s (bureau, JIT) | — |
| Tests de la vue | 4 tests `Avalonia.Headless` sous xUnit v3, 2 s, sans fenêtre, avec capture PNG | lanceur de scénarios maison |
| Export Windows | `dotnet publish`, 16 s ; un seul `.exe` trimmé de **43,5 Mo** (107 Mo sans trimming) | template d'export seul : 100 Mo, plus les assemblies .NET |
| Navigateur | oui (WebAssembly), voir plus bas | impossible en C# |

### Navigateur

- Il faut le workload `wasm-tools` (l'édition des liens de Skia en natif) : installé dans `.tools/dotnet` en 1 min 10, le SDK local passe à 2,3 Go.
- Taille : 12 Mo compressés (brotli) en interprété, 11 Mo en AOT. AOT : 3 min 50 de compilation.
- Débit brut de la même simulation, sur le thread de l'interface : **288 k cycles/s interprété** (11× plus lent que le bureau), **1,58 M cycles/s en AOT** (2× plus lent).
- Pas de thread de simulation : WebAssembly multithread est encore expérimental en .NET 10. La simulation partage l'image avec le rendu (8 ms par image ici) : en AOT, ~750 k cycles/s utiles à 60 images/s pour ce circuit jouet, bien moins pour un vrai 6502 et ses puces. Un onglet en arrière-plan bride `requestAnimationFrame`, donc la simulation s'arrête presque.
- Pas de police à chasse fixe dans le navigateur : l'Editor retombe sur Inter (il faudrait embarquer une police).

## Captures

`shots/` : `desktop-4hz.png`, `desktop-1mhz.png`, `desktop-short-fr.png` (court-circuit : les puces rougissent et fument, en français),
`desktop-editor.png` (coloration 6502), `desktop-console.png`, `desktop-orders.png`, `desktop-zoom.png` (×4, vectoriel net), `trimmed-fr.png` (l'exécutable trimmé).

## Arguments

`--locale=fr --speed=<Hz> --instant --short --collide --stats --bench --tab=<0..3> --zoom=<x> --shot=<png> --after=<s>` ;
dans le navigateur : `?arg=--bench&arg=--locale=fr`.
