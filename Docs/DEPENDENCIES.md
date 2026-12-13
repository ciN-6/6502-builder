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
| .NET SDK | 10.0.404, plus récent dans .NET 10 accepté | `global.json` |
| Avalonia (et Avalonia.Desktop, Avalonia.Themes.Fluent, Avalonia.Fonts.Inter, Avalonia.Headless.XUnit) | 12.2.1 | [nuget.org](https://www.nuget.org/packages/Avalonia/12.2.1), dans les projets |
| Avalonia.AvaloniaEdit | 12.0.0 | [nuget.org](https://www.nuget.org/packages/Avalonia.AvaloniaEdit/12.0.0), dans les projets |
