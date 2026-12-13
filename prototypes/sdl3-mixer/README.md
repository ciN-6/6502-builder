# PROTOTYPE, jetable : SDL3 + SDL3_mixer par SDL3-CS

Essai du ticket [Essai jetable : SDL3_mixer publié et sans périphérique](https://github.com/ciN-6/6502-builder/issues/37),
qui vérifie la recommandation de [Bibliothèque audio pour la vue Avalonia](https://github.com/ciN-6/6502-builder/issues/36).
Paquets : `SDL3-CS` 3.4.20, `SDL3-CS.Windows` / `SDL3-CS.Linux` 3.4.20, `SDL3-CS.Windows.Mixer` /
`SDL3-CS.Linux.Mixer` 3.2.4.15 (SDL 3.4.20, SDL_mixer 3.2.4). Exécuté le 2026-12-13 sur Windows 11, WSL Ubuntu 26.04,
et les runners `ubuntu-latest` et `windows-latest` (workflow `.github/workflows/sdl3-mixer-spike.yml`,
[exécution 49148701958](https://github.com/ciN-6/6502-builder/actions/runs/49148701958)).

```powershell
dotnet run --project Spike -- info rawbug gen play
```

```powershell
dotnet test Sdl3Mixer.slnx
```

```powershell
dotnet publish Spike -c Release -r win-x64 -o publish/win-x64
```

## Résultats

**Verdict : SDL3_mixer tient.** Pas besoin du repli SoundFlow.

### Publication autonome sans trimming

- `dotnet publish -r win-x64` et `-r linux-x64` (autonome, sans trimming, pas en fichier unique) chargent SDL3 et
  SDL3_mixer sans rien de plus : les natifs des paquets atterrissent à côté de l'exécutable. Sur Windows, le son joue
  sur WASAPI (mixeur 48 kHz stéréo float) : un bourdonnement en boucle sur une piste taguée, et des bips et clics
  « fire-and-forget » qui se chevauchent par-dessus.
- Les bibliothèques de codecs facultatives (FLAC, ogg, vorbis, vorbisfile, opus, opusfile, wavpack, libxmp, `gme`,
  et `mpg123` sur Linux) **se retirent sans rien casser** : une cible MSBuild dans `Spike.csproj`
  (`DropOptionalCodecs`) les ôte de la publication. Il ne reste que `SDL3.dll` 2,7 Mo + `SDL3_mixer.dll` 0,34 Mo sous
  Windows, et `libSDL3.so*` + `libSDL3_mixer.so*` sous Linux. Plus de LGPL dans la publication.
- Sous Linux, chaque `.so` est publié trois fois (nom simple, `.so.0`, `.so.0.x.y`), en vraies copies (4,6 Mo pour
  SDL3). `libSDL3_mixer.so` dépend de `libSDL3.so.0` (`NEEDED`) : garder le nom simple (que .NET charge) et le
  `.so.0` ; la copie à version complète semble inutile (déduit des `SONAME`, non essayé seul).
- Sous `dotnet build`/`dotnet run` (sans RID), les natifs restent dans `runtimes/<rid>/native` et SDL_mixer ne trouve
  pas les codecs facultatifs : le développement voit déjà les mêmes formats que la publication.

### Décodeurs réellement compilés

Sans aucune bibliothèque de codec : `WAV, STBVORBIS, DRFLAC, VOC, AIFF, AU, DRMP3, SINEWAVE, RAW`. WAV, Ogg Vorbis,
FLAC et MP3 sont donc **dans** `SDL3_mixer`. SDL_mixer charge en plus, à la volée, les bibliothèques de codecs
trouvées sur le système : le runner `ubuntu-latest` affiche aussi `VORBIS` (libvorbisfile du système). C'est sans
effet pour nous, les formats intégrés suffisent partout.

### Sans carte son

| Machine | Sans `SDL_AUDIO_DRIVER` | `SDL_AUDIO_DRIVER=dummy` |
|---|---|---|
| `ubuntu-latest` (libasound, pas de `/dev/snd`) | `MIX_CreateMixerDevice` rend NULL : « ALSA: Couldn't open audio device: No such file or directory », plus 8 lignes `ALSA lib ...` sur stderr ; pas de plantage | s'ouvre sur `dummy`, S16 44,1 kHz stéréo ; la boucle joue |
| `windows-latest` | NULL, `SDL_GetError` vide, aucun pilote | s'ouvre sur `dummy` |
| WSL Ubuntu 26.04 sans libpulse/libasound | NULL : l'erreur nomme le dernier pilote essayé (« Failed loading libjack.so.0 ») | s'ouvre sur `dummy` |

Le mixeur mémoire (`MIX_CreateMixer` + `MIX_Generate`) marche partout, sans pilote : silence exact avant, RMS 0,386
pendant un bip carré d'amplitude 0,4, silence exact après. La suite xUnit v3 (`Spike.Tests`, 4 tests : mixeur mémoire,
gain par tag, pilote `dummy`, décodeurs intégrés) passe sur les quatre machines.

Conséquences pour la vue : un échec d'ouverture du périphérique est normal et sans danger (NULL, jamais
d'exception), la vue passe en silence ; le message de `SDL_GetError` n'est pas fiable (vide sous Windows). Les tests
demandent `dummy` par `SDL_SetHint("SDL_AUDIO_DRIVER", "dummy")` avant l'initialisation, ou utilisent le mixeur
mémoire.

### `MIX_LoadRawAudio` est mal déclaré dans SDL3-CS

`SDL3-CS` déclare `LoadRawAudio(IntPtr mixer, IntPtr data, UIntPtr datalen, in IntPtr spec)` : l'appel naturel
(`in specPtr`) passe un pointeur vers le pointeur. **Le bug est confirmé, et il est silencieux** : selon ce qui suit le
pointeur en mémoire, SDL_mixer refuse (« Audio data is in unknown/unsupported/corrupt format ») ou **accepte un spec
absurde** (41 canaux à 33 056 Hz, 32 766 canaux sur Linux) et rend un son faux sans erreur.

Correction retenue : notre propre déclaration, dans `Sound.cs` :

```csharp
[LibraryImport("SDL3_mixer", EntryPoint = "MIX_LoadRawAudio")]
[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
public static unsafe partial IntPtr LoadRawAudio(IntPtr mixer, IntPtr data, nuint datalen, SDL.AudioSpec* spec);
```

`in SDL.AudioSpec` ne compile pas (SYSLIB1051 : le champ enum demande `DisableRuntimeMarshalling`) ; le pointeur
explicite oblige à `AllowUnsafeBlocks`. Le repli (envelopper le PCM dans un WAV float en mémoire et passer par
`MIX_LoadAudioIO`) marche aussi.

### Autres pièges vus en chemin

- `MIX_PlayTrack` prend le nombre de boucles dans ses options : un `MIX_SetTrackLoops` appelé avant est écrasé.
  Pour boucler : `SDL_CreateProperties` + `MIX_PROP_PLAY_LOOPS_NUMBER = -1`, passé à `MIX_PlayTrack`.
- Le WSL de test n'avait ni libicu ni client son : le premier tient à .NET (`DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`
  pour l'essai), le second fait tomber SDL en silence, comme prévu.
- Non vérifié : l'écoute réelle sur un bureau Linux (PulseAudio ou PipeWire) ; le son a été ouvert et joué sur WASAPI
  mais personne ne l'a écouté pendant l'essai.
