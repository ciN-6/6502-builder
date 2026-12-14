# 6502 Builder

A desktop game about building a 6502 computer on a breadboard, one stage at a time. It is written in C# with an Avalonia view (`Docs/architecture.md`). What there is to learn and build is in `Docs/scenarios.md`.

## Build, test and run

It needs the .NET 10 SDK; `global.json` fixes the version (`Docs/DEPENDENCIES.md`). From the repository root:

```powershell
dotnet build
```

The CPU tests run the Harte and Klaus Dormann suites, which are GPL and never committed: download them once into `tests/data/` (Git Bash on Windows). Without them those tests fail and say so.

```sh
sh tests/fetch-tests.sh
```

```powershell
dotnet test
```

`HARTE_FULL=1` runs every Harte test downloaded rather than the first hundred per opcode; `sh tests/fetch-tests.sh full` downloads the whole suite (about 1 GB).

```powershell
dotnet run --project src/RetroComputer.View
```

The CPU benchmark (simulated cycles per real second) runs by hand, never in CI, and only in Release because Debug turns the JIT optimisations off: `dotnet run -c Release --project bench/RetroComputer.Benchmarks` (`-- --job short` for a quick run).
