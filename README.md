# 6502 Builder

A desktop game about building a 6502 computer on a breadboard, one stage at a time. It is written in C# with an Avalonia view (`Docs/architecture.md`). What there is to learn and build is in `Docs/scenarios.md`.

## Build, test and run

It needs the .NET 10 SDK; `global.json` fixes the version (`Docs/DEPENDENCIES.md`). From the repository root:

```powershell
dotnet build
```

```powershell
dotnet test
```

```powershell
dotnet run --project src/RetroComputer.View
```
