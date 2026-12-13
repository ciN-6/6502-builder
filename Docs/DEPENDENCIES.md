# Dépendances

Le SDK .NET est épinglé et installé en local dans `.tools/` (ignoré par git), sans rien toucher
au système : pas de gestionnaire de paquets, pas de `PATH` modifié, rien dans `%APPDATA%` ni
`~/.local`. Windows x64 et Linux x86_64. La vue est en Avalonia (ADR-0010) : tout se compile,
se teste et se publie avec ce seul SDK, sans moteur ni template d'export.

**Prérequis : Python 3.9 ou plus récent** sur le `PATH` (`python3`, `python` ou, sous Windows,
`py -3`), bibliothèque standard seulement. La logique des scripts est en Python (`tools/*.py`) ;
les `.ps1` et `.sh` sont de simples relais qui trouvent Python.

```powershell
.\tools\install.ps1
```

```bash
bash tools/install.sh
```

Le script télécharge l'archive du SDK dans `.tools/`, vérifie son empreinte (téléchargée ou déjà
en cache ; un téléchargement qui ne correspond pas est jeté), puis l'extrait dans `.tools/dotnet/`
sans jamais écraser un SDK existant : relancé, il ne fait que vérifier. Le cache NuGet vit dans
`.tools/nuget/packages/`.

Lancer `dotnet` par `tools/dotnet.ps1` (ou `tools/dotnet.sh`), qui met le SDK local en tête du
`PATH` et garde ses caches dans `.tools/` ; tous les arguments passent à `dotnet` tels quels
(`.\tools\dotnet.ps1 test`).

| Component | Pin | URL | Hash |
|---|---|---|---|
| .NET SDK (Windows x64) | 10.0.405 | [zip](https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.405/dotnet-sdk-10.0.405-win-x64.zip) | SHA-512 `0f6f74b00a3a610520f722ae54ef00fdd5039df797eae23f42ed705a0d7d156759ca4aedbf888f5039d60d75e9a547e330e03e3f73a567a06c519fb09237c282` |
| .NET SDK (Linux x64) | 10.0.405 | [tarball](https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.405/dotnet-sdk-10.0.405-linux-x64.tar.gz) | SHA-512 `04194d97c08e371b9a91fa0617ad23dc6b228d3f7c776201c01af1433d569f95f3f30c88c6617c3bbc70f54eb8b4c4333a8b02bdb3ec80fb684dce54e2a37da5` |
| Avalonia (et Avalonia.Desktop, Avalonia.Themes.Fluent, Avalonia.Fonts.Inter, Avalonia.Headless.XUnit) | 12.2.1 | [nuget.org](https://www.nuget.org/packages/Avalonia/12.2.1), restauré par `dotnet build` dans `.tools/nuget/packages` | aucun (NuGet) |
| Avalonia.AvaloniaEdit | 12.0.0 | [nuget.org](https://www.nuget.org/packages/Avalonia.AvaloniaEdit/12.0.0) | aucun (NuGet) |

L'empreinte du SDK est un SHA-512, celui que Microsoft publie. Pour changer de version, modifier
la ligne ici suffit : `tools/install.py` et `tools/dotnet.py` lisent cette table. Garder le début
des libellés de la colonne Component (`.NET SDK (Windows x64`, etc.) : les scripts trouvent leurs
lignes par ce préfixe. Les versions des paquets NuGet se fixent dans les projets ; la table les
rappelle.
