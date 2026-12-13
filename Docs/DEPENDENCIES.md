# Dépendances

La chaîne d'outils Godot .NET est épinglée et installée en local dans `.tools/` (ignoré par git),
sans rien toucher au système : pas de gestionnaire de paquets, pas de `PATH` modifié, rien dans
`%APPDATA%` ni `~/.local`. Windows x64 et Linux x86_64.

**Prérequis : Python 3.9 ou plus récent** sur le `PATH` (`python3`, `python` ou, sous Windows,
`py -3`), bibliothèque standard seulement. La logique des scripts est en Python (`tools/*.py`) ;
les `.ps1` et `.sh` sont de simples relais qui trouvent Python.

```powershell
.\tools\install.ps1
```

```bash
bash tools/install.sh
```

Le script télécharge les archives dans `.tools/`, vérifie leur empreinte (téléchargées ou déjà en
cache ; un téléchargement qui ne correspond pas est jeté), puis extrait sans jamais écraser un
fichier existant : relancé, il ne fait que vérifier. Il installe :

- l'éditeur Godot .NET dans `.tools/Godot_v<version>_mono_<plateforme>/`, en **mode autonome**
  (un fichier `._sc_` à côté) : ses réglages et ses templates d'export vivent dans
  `editor_data/` à côté de lui ;
- les templates d'export x86_64 de la **plateforme hôte seulement**, dans
  `editor_data/export_templates/<version>/` (l'archive contient toutes les plateformes) ;
- le SDK .NET dans `.tools/dotnet/`, et le cache NuGet dans `.tools/nuget/packages/`.

Lancer Godot par `tools/godot.ps1` (ou `tools/godot.sh`), qui met le SDK local en tête du `PATH` ;
tous les arguments passent à Godot tels quels (`.\tools\godot.ps1 -e` ouvre l'éditeur).
Lancé directement depuis l'explorateur, l'éditeur chercherait un SDK .NET installé sur la machine.

| Component | Pin | URL | Hash |
|---|---|---|---|
| Godot engine, .NET edition (Windows x64) | 4.8-stable | [release zip](https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_win64.zip) | `b541d52f0da14d4e568d1bea2a60f3d3d35fd3598d9ccf18c831ba5b276dadf6` |
| Godot engine, .NET edition (Linux x86_64) | 4.8-stable | [release zip](https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_linux_x86_64.zip) | `f470bda737ca82c46049b8a94886f56242652b3d65e3dae40606a34a53d60324` |
| Godot export templates, .NET edition (all platforms) | 4.8-stable | [tpz](https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_export_templates.tpz) | `f2c760514f465d963bd50a213e3f13c8eac1dd225cd2ed1985f854e80ff79cfd` |
| .NET SDK (Windows x64) | 10.0.405 | [zip](https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.405/dotnet-sdk-10.0.405-win-x64.zip) | SHA-512 `0f6f74b00a3a610520f722ae54ef00fdd5039df797eae23f42ed705a0d7d156759ca4aedbf888f5039d60d75e9a547e330e03e3f73a567a06c519fb09237c282` |
| .NET SDK (Linux x64) | 10.0.405 | [tarball](https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.405/dotnet-sdk-10.0.405-linux-x64.tar.gz) | SHA-512 `04194d97c08e371b9a91fa0617ad23dc6b228d3f7c776201c01af1433d569f95f3f30c88c6617c3bbc70f54eb8b4c4333a8b02bdb3ec80fb684dce54e2a37da5` |
| Godot.NET.Sdk | 4.8.0 | [nuget.org](https://www.nuget.org/packages/Godot.NET.Sdk/4.8.0), restauré par `dotnet build` dans `.tools/nuget/packages` | aucun (NuGet) |

Sans préfixe, l'empreinte est un SHA-256 (celui que GitHub publie pour chaque fichier de
release) ; Microsoft publie un SHA-512 pour les archives du SDK. Pour changer de version, modifier
la ligne ici suffit : `tools/install.py` et `tools/godot.py` lisent cette table. Garder le début
des libellés de la colonne Component (`Godot engine, .NET edition (Windows x64`, etc.) : les
scripts trouvent leurs lignes par ce préfixe.

L'archive des templates pèse environ 1,2 Go ; elle reste dans `.tools/` comme cache.
