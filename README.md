# 6502 Builder

A desktop game about building a 6502 computer on a breadboard, one stage at a time. It is written in C# with an Avalonia view (`Docs/architecture.md`). What there is to learn and build is in `Docs/scenarios.md`.

## Play

No release yet: the first one comes with the first `v*` tag. Until then, the [Release candidate](https://github.com/ciN-6/6502-builder/actions/workflows/release-candidate.yml) workflow (`.github/workflows/release-candidate.yml`) packages the game for Windows, Linux and macOS (Apple Silicon) on demand. To start it, with write access to the repository, click *Run workflow* on its page and keep the `main` branch, or run `gh workflow run release-candidate.yml`. Open its latest successful run and download, under *Artifacts* at the bottom of its page (signed in to GitHub):

- **Windows** (`6502-builder-win-x64`): unzip it anywhere and run `RetroComputer.View.exe`. SmartScreen may warn about an unknown publisher: *More info*, then *Run anyway*.
- **Linux** (`6502-builder-linux-x64`): unzip it, then `tar -xzf 6502-builder-linux-x64.tar.gz` and run `6502-builder/RetroComputer.View`.
- **macOS** (`6502-builder-osx-arm64`, Apple Silicon only): unzip it, then double-click `6502-builder-osx-arm64.tar.gz` to get `6502 Builder.app`. The app is not signed by a registered developer, so Gatekeeper blocks it the first time ("cannot be opened" or "is damaged"). To open it anyway, try once, then in *System Settings*, *Privacy & Security*, click *Open Anyway* (on macOS 14 and earlier, right-click the app and choose *Open* also works). Or remove the quarantine in a terminal: `xattr -dr com.apple.quarantine "6502 Builder.app"`.

Each package is self-contained: no .NET to install. The game's content is the core mod, in `mods/core/` beside the executable (inside `Contents/MacOS/` in the `.app`); keep it there. Careers and settings are saved in your user folder, not beside the game.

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

The packages above are made with plain `dotnet publish`, one per platform, self-contained and untrimmed (ADR-0010); published for macOS, the view is also packaged as `6502 Builder.app` beside the publish folder (signed ad hoc only when published on a Mac). Started with `--smoke-test`, the game loads its mods, opens its window and quits: exit code 0 only if the core mod loaded. CI assembles the three packages and runs it on each, for every pull request and again after its merge, unless only documentation changed, but keeps none of them.

```powershell
dotnet publish src/RetroComputer.View -c Release -r win-x64 --self-contained -p:PublishTrimmed=false -o publish/win-x64
```

The CPU benchmark (simulated cycles per real second) runs by hand, never in CI, and only in Release because Debug turns the JIT optimisations off: `dotnet run -c Release --project bench/RetroComputer.Benchmarks` (`-- --job short` for a quick run).
