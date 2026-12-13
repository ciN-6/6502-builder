# Build, test et export Godot 4 .NET dans GitHub Actions

Recherche pour l'issue #6 (carte #1). État vérifié le 2026-12-12. Godot stable courant : **4.8-stable** (publié le 2026-12-10).

## Réponse courte

- **Tests** : la librairie de simulation (pur C#) se teste avec `actions/setup-dotnet` + `dotnet test` sur `ubuntu-latest`. Godot n'est pas nécessaire pour ce job.
- **Export** : la voie la plus directe et la plus à jour est **`chickensoft-games/setup-godot@v2`** (v2.5.0, 2026-12-11, déjà adaptée à 4.8). Elle installe l'éditeur Godot .NET et les templates d'export .NET, avec cache. Ensuite on lance `godot --headless --export-release "<preset>" <chemin>` une fois par preset. Un seul runner Linux peut en principe exporter les trois plateformes, mais **ce n'est pas encore vérifié pour C#** (voir « Points à vérifier »).
- **Publication** : la release GitHub se fait avec `softprops/action-gh-release` ou `ncipollo/release-action`, déclenchée par un tag `v*`. Pour itch.io, on appelle `butler push <dossier> user/jeu:channel` avec le secret `BUTLER_API_KEY`.
- **macOS** : sans compte Apple Developer (99 USD/an), l'app est seulement signée ad hoc ou pas signée du tout. Gatekeeper la bloque au premier lancement. Sur macOS 15 (Sequoia) et plus, le joueur doit passer par Réglages Système > Confidentialité et sécurité > « Ouvrir quand même », ou retirer l'attribut de quarantaine avec `xattr`.
- **Coût** : gratuit sur un dépôt public avec les runners standard, macOS et Windows compris.

## 1. Ce qu'impose Godot 4 .NET

- Il faut la version **.NET de l'éditeur** et le **SDK .NET**. « Godot 4.8 requires .NET 10 or later. » ([C# basics, docs 4.8](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html))
- L'export C# est supporté sur Linux, Windows et macOS. Il n'est **pas** supporté sur le web : on garde donc le prototype JS sur Pages. Android et iOS sont expérimentaux. (même page)
- L'export en ligne de commande demande un **binaire éditeur**, pas un template. Les templates d'export doivent être installés pour cet éditeur. Les options utiles sont `--headless` (obligatoire sans GPU, donc en CI), `--export-release`, `--export-debug`, `--export-pack` et `--build-solutions`. Le dossier de sortie doit exister, et un chemin relatif se résout par rapport à `project.godot`. ([Command line tutorial](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html))
- `export_presets.cfg` doit être versionné. `.godot/export_credentials.cfg` (mots de passe, clés) doit rester hors du dépôt. ([Exporting projects](https://docs.godotengine.org/en/stable/tutorials/export/exporting_projects.html))
- À l'export, Godot lance **`dotnet publish -c ExportRelease -r <RID> --self-contained true`**. Le runtime .NET est donc embarqué dans le jeu : le joueur n'a rien à installer. Les assemblies vont dans un dossier `data_<Projet>_<plateforme>_<arch>` à distribuer à côté de l'exécutable. Ils peuvent aussi être intégrés au PCK avec l'option de preset `dotnet/embed_build_outputs` (désactivée par défaut, ignorée sur macOS). ([ExportPlugin.cs @4.8-stable](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/editor/GodotTools/GodotTools/Export/ExportPlugin.cs), [BuildSystem.cs @4.8-stable](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/editor/GodotTools/GodotTools/Build/BuildSystem.cs))
- Le SDK .NET doit donc être présent sur le runner **au moment de l'export**, pas seulement pour les tests.

## 2. Où trouver les templates d'export .NET

- Ils sont dans les releases GitHub officielles, par exemple [godotengine/godot 4.8-stable](https://github.com/godotengine/godot/releases/tag/4.8-stable) (également sur `godotengine/godot-builds`) :
  - `Godot_v4.8-stable_mono_export_templates.tpz` fait **~1,18 Go** (le `.tpz` non .NET fait ~1,35 Go).
  - Éditeur Linux .NET : `Godot_v4.8-stable_mono_linux_x86_64.zip` (~98 Mo). À partir de 4.8, l'éditeur macOS est distribué **par architecture** (`mono_macos.arm64.zip` / `mono_macos.x86_64.zip`).
- Le `.tpz` est un zip. Il s'installe dans `<données éditeur>/export_templates/<version>.mono/`, par exemple `~/.local/share/godot/export_templates/4.8.stable.mono/` sous Linux, `%APPDATA%\Godot\` sous Windows et `~/Library/Application Support/Godot/` sous macOS. ([Data paths](https://docs.godotengine.org/en/stable/tutorials/io/data_paths.html) ; la convention de dossier `.stable.mono` vient du [mono.Dockerfile de godot-ci](https://github.com/abarichello/godot-ci/blob/master/mono.Dockerfile))
- Le `.tpz` 4.8 .NET contient un seul `macos.zip`. La doc annonce un binaire **Universal 2** (x86_64 + arm64) ([Exporting for macOS](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_macos.html)), et `ExportPlugin.cs` publie alors les deux RID `osx-x64` et `osx-arm64`.

## 3. Actions et images maintenues (état au 2026-12-12)

| Outil | Type | Dernière version | Godot 4.8 .NET ? | Remarques |
|---|---|---|---|---|
| [chickensoft-games/setup-godot](https://github.com/chickensoft-games/setup-godot) | Action (node24) | v2.5.0, 2026-12-11 | **Oui** (v2.5.0 gère les zips macOS par arch de 4.8) | Linux/Windows/macOS. `use-dotnet: true` (défaut), `include-templates: true`, `cache: true` (défaut). Met `godot` dans le PATH. Peut lire la version depuis `global.json` (`msbuild-sdks.Godot.NET.Sdk`). Ne fait **pas** l'export : on écrit les commandes soi-même. |
| [firebelley/godot-export](https://github.com/firebelley/godot-export) | Action | v8.0.0, 2026-05-28 | Probablement, en lui donnant les URL mono 4.8 | Lit `export_presets.cfg` et exporte tous les presets. Options `cache` et `archive_output`. Runner Linux seulement. Exemple du README encore en 4.0 / tuxfamily. Pour Mono, il « ne demande pas de config supplémentaire », mais n'installe pas le SDK .NET : il faut ajouter `setup-dotnet` avant. |
| [abarichello/godot-ci](https://github.com/abarichello/godot-ci) → image Docker `barichello/godot-ci:mono-<ver>` | Conteneur | `mono-4.7.2` (2026-08-18) | **Non, pas encore** | Le workflow « Release 4.8-stable » a **échoué** le 2026-12-11 à l'étape « Get Version ». Cause probable : `get_dotnet_version.sh` ne connaît pas 4.8 (il s'arrête à 4.7 → SDK 9.0, alors que 4.8 demande .NET 10). Contient butler, très utilisé pour itch.io. |

Pour la publication :

- [softprops/action-gh-release](https://github.com/softprops/action-gh-release) v3.0.6 (actif) et [ncipollo/release-action](https://github.com/ncipollo/release-action) v1.21.0 (actif). On peut aussi utiliser `gh release create/upload`, préinstallé sur les runners.
- butler : [remarkablegames/setup-butler](https://github.com/remarkablegames/setup-butler) v3.0.4 (actif, peu d'étoiles) et [yeslayla/butler-publish-itchio-action](https://github.com/yeslayla/butler-publish-itchio-action) v1.2.0 (2026-03). Le plus simple et le plus sûr reste de télécharger butler depuis broth (voir §5).

**Recommandation** : `setup-godot` + des commandes d'export explicites. C'est la seule option à jour pour 4.8 .NET aujourd'hui, elle tourne sur les trois OS, elle cache tout, et on garde le contrôle. Évitons l'image Docker tant que `mono-4.8` n'existe pas.

## 4. Esquisse de workflow (non testée)

```yaml
# .github/workflows/release.yml (sur une branche, pas sur main pour l'instant)
on:
  push: { tags: ["v*"] }
  pull_request:
jobs:
  test:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v7
      - uses: actions/setup-dotnet@v6
        with: { global-json-file: global.json, cache: true, cache-dependency-path: "**/packages.lock.json" }
      - run: dotnet test --configuration Release

  export:
    needs: test
    runs-on: ubuntu-latest          # à valider pour les 3 cibles ; sinon matrice d'OS
    env: { DOTNET_CLI_TELEMETRY_OPTOUT: true, DOTNET_NOLOGO: true }
    steps:
      - uses: actions/checkout@v7
      - uses: actions/setup-dotnet@v6
        with: { global-json-file: global.json }
      - uses: chickensoft-games/setup-godot@v2
        with: { version: global.json, use-dotnet: true, include-templates: true }
      - run: godot --headless --path game --import || true   # premier import des ressources
      - run: |
          mkdir -p build/windows build/linux build/macos
          godot --headless --path game --export-release "Windows Desktop" ../build/windows/6502-builder.exe
          godot --headless --path game --export-release "Linux"           ../build/linux/6502-builder.x86_64
          godot --headless --path game --export-release "macOS"           ../build/macos/6502-builder.zip
      - uses: actions/upload-artifact@v7
        with: { name: builds, path: build/ }
      # sur tag : release GitHub
      - if: startsWith(github.ref, 'refs/tags/')
        uses: softprops/action-gh-release@v3
        with: { files: "build/**/*" }   # en pratique : zipper windows/ et linux/ avant (dossier data_* à côté)
      # sur tag : itch.io
      - if: startsWith(github.ref, 'refs/tags/')
        env: { BUTLER_API_KEY: "${{ secrets.BUTLER_API_KEY }}" }
        run: |
          curl -L -o butler.zip https://broth.itch.zone/butler/linux-amd64/LATEST/archive/default
          unzip butler.zip -d butler && chmod +x butler/butler
          ./butler/butler push build/windows user/6502-builder:windows --userversion "${GITHUB_REF_NAME#v}"
          ./butler/butler push build/linux   user/6502-builder:linux   --userversion "${GITHUB_REF_NAME#v}"
          ./butler/butler push build/macos   user/6502-builder:mac     --userversion "${GITHUB_REF_NAME#v}"
```

Les noms de presets, le dossier `game/` et `user/6502-builder` sont des exemples.

## 5. Publication

**Releases GitHub**

- Jusqu'à 1000 assets par release, **chaque fichier < 2 Gio**, sans limite de taille totale ni de bande passante. ([About releases](https://docs.github.com/en/repositories/releasing-projects-on-github/about-releases))
- Le job doit avoir `permissions: contents: write`.

**itch.io via butler** ([docs butler](https://itch.io/docs/butler/))

- Installation en CI : télécharger depuis **broth**, dont les URL sont stables, par exemple `https://broth.itch.zone/butler/linux-amd64/LATEST/archive/default`. Les liens de la page itch.io expirent. ([Installing](https://itch.io/docs/butler/installing.html))
- Authentification : variable d'environnement **`BUTLER_API_KEY`**, la clé de source `wharf` dans la page API keys d'itch.io, stockée en secret GitHub. Si elle fuit dans un log public, il faut la révoquer immédiatement. ([Login](https://itch.io/docs/butler/login.html))
- `butler push <dossier|zip> user/jeu:channel [--userversion X | --userversion-file f]`. Les channels `windows`/`win`, `linux` et `mac`/`osx` étiquettent automatiquement la plateforme. Les envois sont incrémentaux : seuls les octets modifiés partent, typiquement 5 à 20 %. Un dossier qui ne contient qu'un `.zip` est décompressé automatiquement, sauf avec `--no-auto-unzip`. ([Pushing](https://itch.io/docs/butler/pushing.html))
- Ce mode incrémental convient bien à nos builds, dont environ 100 Mo de runtime ne changent presque jamais d'une version à l'autre.

## 6. macOS : signature et notarisation

D'après [Exporting for macOS](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_macos.html) et [Running Godot apps on macOS](https://docs.godotengine.org/en/stable/tutorials/export/running_on_macos.html) :

- Par défaut, macOS n'exécute que les apps **signées et notarisées**. La notarisation exige un **certificat Apple Developer ID**, donc l'Apple Developer Program à **99 USD/an** ([Apple Developer Program](https://developer.apple.com/programs/)).
- On peut signer et notariser **depuis Linux ou Windows** avec `rcodesign` : il faut un certificat PKCS#12 + son mot de passe, puis une clé API App Store Connect pour la notarisation, et enfin `rcodesign staple`. Depuis macOS, ce sont `codesign` et `notarytool` qui s'en chargent.
- Les projets .NET activent toujours les entitlements JIT, mémoire non signée et variables DYLD (option cachée).
- Sans Developer ID : on règle Codesign sur « Built-in (ad-hoc only) » et la notarisation sur « Disabled ». Ce que vit le joueur :
  - **ad hoc, non notarisé** : Gatekeeper bloque le premier lancement. Le joueur doit autoriser l'app manuellement.
  - **simplement signé par l'éditeur de liens** (templates officiels sans signature) : le joueur doit lancer `xattr -dr com.apple.quarantine "6502 Builder.app"` dans le Terminal.
- **Sur macOS Sequoia (15) et plus, le Ctrl-clic > Ouvrir ne contourne plus Gatekeeper.** Il faut aller dans Réglages Système > Confidentialité et sécurité. ([Apple, 2024-08-06](https://developer.apple.com/news/?id=saqachfa)) La doc Godot décrit encore l'ancien parcours.
- Lancée depuis Téléchargements ou encore en quarantaine, l'app subit la « path randomization », ce qui casse les chemins relatifs. Il faut la déplacer dans `/Applications`.
- Le format DMG ne s'exporte que depuis macOS. Le format `.zip` marche partout. Un `.app` exporté depuis Windows perd le bit exécutable, ce qui n'arrive pas avec le zip.
- **Conséquence pratique** : pour une distribution gratuite, on peut commencer sans signature (ad hoc + instructions `xattr` ou « Ouvrir quand même » sur la page de téléchargement). La signature et la notarisation (99 USD/an + secrets en CI) restent une décision séparée.

**Windows**, à titre de comparaison : la signature est optionnelle. Elle se fait avec `signtool` sous Windows ou **`osslsigncode`** ailleurs, et un certificat de signature est nécessaire. ([Exporting for Windows](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_windows.html)) Sans signature, Windows SmartScreen affichera un avertissement au premier lancement. La doc Godot ne le décrit pas ; c'est le comportement connu de Windows.

## 7. Taille des binaires

Mesures tirées du `.tpz` .NET 4.8 officiel (répertoire zip lu à distance) :

| Template (release, x86_64) | Taille brute | Compressé (zip) |
|---|---|---|
| `windows_release_x86_64.exe` | ~105 Mo | ~37 Mo |
| `linux_release.x86_64` | ~76 Mo | ~30 Mo |
| `macos.zip` (universel) | ~119 Mo | ~119 Mo (déjà zippé) |

S'y ajoutent le **runtime .NET self-contained** (dossier `data_*`, plusieurs dizaines de Mo, à mesurer sur notre projet) et le PCK du jeu, qui sera petit pour 6502 Builder. On peut donc viser **~50–80 Mo zippé par plateforme**, et plus pour macOS (universel = deux runtimes). C'est très loin de la limite de 2 Gio par asset GitHub.

## 8. Runners, cache et coût

- **Runners hébergés** ([actions/runner-images](https://github.com/actions/runner-images)) : `ubuntu-latest` = Ubuntu 26.04, `windows-latest` = Windows Server 2025, `macos-latest` = macOS 26 arm64. `setup-godot` tourne sur les trois.
- **Coût** : les runners standard sont **gratuits sur un dépôt public**, Windows et macOS compris. Seuls les « larger runners » sont facturés. Le cache est de 10 Go inclus par dépôt. ([Billing GitHub Actions](https://docs.github.com/en/billing/concepts/product-billing/github-actions)) Pour mémoire, en privé : Linux 0,006 USD/min, Windows 0,010 USD/min, macOS 0,062 USD/min.
- **Cache** :
  - `setup-godot` cache l'éditeur et les templates par défaut (`cache: true`). C'est indispensable : sans cache, on retélécharge ~1,2 Go de templates à chaque run.
  - `actions/setup-dotnet` avec `cache: true` cache NuGet, à condition d'avoir des `packages.lock.json`.
  - Optionnellement, `actions/cache` sur `.godot/imported`, avec une clé basée sur le hash des assets, pour éviter de réimporter les ressources.
- **Artefacts** : 500 Mo de stockage inclus sur le plan Free pour les dépôts privés. On pourra mettre une rétention courte (`retention-days`) sur les builds de PR.

## Points à vérifier (spike recommandé)

1. **Export croisé C# depuis Linux vers Windows et macOS.** `dotnet publish -r win-x64` / `osx-arm64` en self-contained marche en général hors de l'OS cible, et l'exemple godot-ci exporte macOS depuis Linux (sans C#). Mais la doc Godot ne le confirme pas pour .NET. Si ça échoue, on passe à une matrice `ubuntu` / `windows` / `macos` avec `setup-godot` sur chaque OS. C'est gratuit en public, juste plus lent.
2. **Icône et métadonnées de l'exe Windows depuis Linux.** `godot-export` documente le passage par `rcedit` via Wine. La doc Godot 4.8 dit seulement que l'icône du projet est convertie automatiquement. Il faut vérifier le résultat sur un export Linux.
3. **Premier import.** Sur un checkout neuf, il faut peut-être lancer `godot --headless --import` (ou `--build-solutions`) avant `--export-release`. La doc ne dit que `--export-debug` / `--export-pack` « implies --import ».
4. **Taille réelle** du dossier `data_*` (runtime .NET) pour chaque plateforme.
5. **`barichello/godot-ci:mono-4.8`** : surveiller sa sortie si on préfère un conteneur.

## Sources

- Docs Godot 4.8 : [C# basics](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html), [Exporting projects](https://docs.godotengine.org/en/stable/tutorials/export/exporting_projects.html), [Command line](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html), [Exporting for macOS](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_macos.html), [Running on macOS](https://docs.godotengine.org/en/stable/tutorials/export/running_on_macos.html), [Exporting for Windows](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_windows.html), [Data paths](https://docs.godotengine.org/en/stable/tutorials/io/data_paths.html)
- Code Godot 4.8-stable : [ExportPlugin.cs](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/editor/GodotTools/GodotTools/Export/ExportPlugin.cs), [BuildSystem.cs](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/editor/GodotTools/GodotTools/Build/BuildSystem.cs) ; [release 4.8-stable](https://github.com/godotengine/godot/releases/tag/4.8-stable)
- Actions : [chickensoft-games/setup-godot](https://github.com/chickensoft-games/setup-godot) (+ [notes v2.5.0](https://github.com/chickensoft-games/setup-godot/releases/tag/v2.5.0)), [firebelley/godot-export](https://github.com/firebelley/godot-export), [abarichello/godot-ci](https://github.com/abarichello/godot-ci) (+ [get_dotnet_version.sh](https://github.com/abarichello/godot-ci/blob/master/get_dotnet_version.sh), [tags Docker Hub](https://hub.docker.com/r/barichello/godot-ci/tags)), [softprops/action-gh-release](https://github.com/softprops/action-gh-release), [ncipollo/release-action](https://github.com/ncipollo/release-action), [remarkablegames/setup-butler](https://github.com/remarkablegames/setup-butler), [yeslayla/butler-publish-itchio-action](https://github.com/yeslayla/butler-publish-itchio-action)
- butler : [Installing](https://itch.io/docs/butler/installing.html), [Login](https://itch.io/docs/butler/login.html), [Pushing](https://itch.io/docs/butler/pushing.html)
- GitHub : [Billing Actions](https://docs.github.com/en/billing/concepts/product-billing/github-actions), [About releases](https://docs.github.com/en/repositories/releasing-projects-on-github/about-releases), [runner-images](https://github.com/actions/runner-images)
- Apple : [Sequoia runtime protection](https://developer.apple.com/news/?id=saqachfa), [Apple Developer Program](https://developer.apple.com/programs/)
