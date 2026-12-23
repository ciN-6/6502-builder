# Dépendances

La seule chaîne d'outils est le **SDK .NET 10**, installé normalement sur la machine. La vue est en
Avalonia (ADR-0010) : tout se compile, se teste et se publie avec `dotnet`, sans moteur ni
template d'export.

```powershell
winget install Microsoft.DotNet.SDK.10
```

Sous Linux, suivre [les instructions de Microsoft](https://learn.microsoft.com/dotnet/core/install/linux).
En CI, `actions/setup-dotnet` avec `global-json-file: global.json`.

`global.json`, à la racine, fixe la version : le SDK 10.0.404 ou un plus récent de .NET 10
(`rollForward: latestFeature`), jamais .NET 11. Si aucun SDK installé ne convient, `dotnet`
s'arrête et dit lequel installer. Pour changer de version, modifier `global.json`.

```powershell
dotnet build
```

```powershell
dotnet test
```

| Component | Pin | Where |
|---|---|---|
| .NET SDK, et `dotnet test` en mode Microsoft Testing Platform (`"test": { "runner": "Microsoft.Testing.Platform" }`) | 10.0.404, plus récent dans .NET 10 accepté | `global.json` |
| xunit.v3.mtp-v2 (xUnit v3 sur MTP v2 ; amène xunit.v3.assert 3.2.2, xunit.analyzers, Microsoft.Testing.Platform 2.0.2). Rester en 3.x : Avalonia.Headless.XUnit 12.2.1 échoue avec xUnit 4.x. Ni `Microsoft.NET.Test.Sdk` ni `xunit.runner.visualstudio` | 3.2.2 | [nuget.org](https://www.nuget.org/packages/xunit.v3.mtp-v2/3.2.2), dans `tests/Directory.Build.props` |
| Microsoft.CodeAnalysis.CSharp (amène Microsoft.CodeAnalysis.Common 5.0.0 et les règles pour auteurs d'analyseurs Microsoft.CodeAnalysis.Analyzers 3.11.0). Plancher de tous les SDK .NET 10 (Visual Studio 18.0) : un analyseur compilé contre un Roslyn plus récent que le compilateur qui le charge ne tourne pas (avertissement CS9057). Ne monter qu'avec le plancher, jamais pour suivre le SDK | 5.0.0 | [nuget.org](https://www.nuget.org/packages/Microsoft.CodeAnalysis.CSharp/5.0.0), dans `RetroComputer.Analyzers` et ses tests |
| Avalonia (et Avalonia.Desktop, Avalonia.Skia, Avalonia.Themes.Fluent, Avalonia.Fonts.Inter, Avalonia.Headless.XUnit) | 12.2.1 | [nuget.org](https://www.nuget.org/packages/Avalonia/12.2.1), dans les projets |
| Unscii 16 et Unscii 8 (polices pixel, `unscii-16.ttf` et `unscii-8.ttf`, par Viznut ; domaine public selon la page de l'auteur, [viznut.fi/unscii](https://viznut.fi/unscii/) ; seule la variante `unscii-16-full`, non utilisée ici, est sous GPL à cause d'Unifont ; aucun texte de licence à livrer). Embarquées en `AvaloniaResource` sous `RetroComputer.View/Assets/Fonts/Unscii16` et `Unscii8` : les deux fichiers portent la même famille `unscii`, chacun a donc son dossier. Se charge sous le nom `unscii`, jamais `#unscii 16` | 1.0 (fichiers du 24-2-2021) | [github.com/viznut/unscii](https://github.com/viznut/unscii/tree/master/fontfiles), [pelulamu.net/unscii](http://pelulamu.net/unscii/) |
| JetBrains Mono (police de lecture, `JetBrainsMono-Regular.ttf`) ; SIL Open Font License 1.1 : le texte (`OFL.txt`, avec la mention de droits de « The JetBrains Mono Project Authors ») est embarqué avec la police et livré à côté de l'exécutable, `licenses/JetBrainsMono-OFL.txt` | fichiers de la branche `master` de JetBrains/JetBrainsMono, droits 2020 | [github.com/JetBrains/JetBrainsMono](https://github.com/JetBrains/JetBrainsMono), dans `RetroComputer.View/Assets/Fonts/JetBrainsMono` |
| BenchmarkDotNet (banc du CPU, lancé à la main en Release, hors CI) | 0.15.8 | [nuget.org](https://www.nuget.org/packages/BenchmarkDotNet/0.15.8), dans `bench/RetroComputer.Benchmarks` |
| Avalonia.AvaloniaEdit | 12.0.0 | [nuget.org](https://www.nuget.org/packages/Avalonia.AvaloniaEdit/12.0.0), dans les projets |
| Markdig (aucune dépendance pour `net8.0` et plus ; HTML, images et titres soulignés retirés du pipeline) | 1.6.0 | [nuget.org](https://www.nuget.org/packages/Markdig/1.6.0), dans `RetroComputer.Presentation` |
| CommunityToolkit.Mvvm (aucune dépendance pour `net8.0` et plus, aucun toolkit graphique) | 8.4.2 | [nuget.org](https://www.nuget.org/packages/CommunityToolkit.Mvvm/8.4.2), dans `RetroComputer.Presentation` |
| SDL3-CS (liaisons, et natifs SDL 3.4.20 : SDL3-CS.Windows, SDL3-CS.Linux, plus tard SDL3-CS.MacOS) | 3.4.20 | [nuget.org](https://www.nuget.org/packages/SDL3-CS/3.4.20), dans `RetroComputer.View` |
| SDL3-CS.Windows.Mixer, SDL3-CS.Linux.Mixer (natifs SDL_mixer 3.2.4), plus tard SDL3-CS.MacOS.Mixer | 3.2.4.15 | [nuget.org](https://www.nuget.org/packages/SDL3-CS.Windows.Mixer/3.2.4.15), dans `RetroComputer.View` |

Le son passe par SDL3 et SDL3_mixer (zlib). Les natifs viennent des paquets NuGet, rien n'est à installer
sous Windows. Sous Linux, SDL charge le client son du système (PipeWire, PulseAudio ou ALSA) : sans lui, ou
sans carte son, le jeu reste muet sans erreur. La publication ne garde que `SDL3` et `SDL3_mixer` et retire
les bibliothèques de codecs facultatives des paquets `.Mixer` (dont `gme` et `mpg123`, LGPL) : WAV, Ogg, FLAC
et MP3 sont compilés dans SDL3_mixer. Pour monter de version, refaire tourner l'essai du tag
`archive/prototype-sdl3-mixer` (publication, décodeurs, pilote `dummy`, déclaration de `MIX_LoadRawAudio`).
