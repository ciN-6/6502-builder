# Test and benchmark packages for .NET 10

Research for ticket #53 (child of map #44). Researched on 2026-12-13.

Package versions, dates and dependency ranges come from the NuGet API (registration and catalog entries). Repository facts come from the GitHub API and the repositories' own files at the named tag or branch on that date. "Checked locally" means a throwaway project in a temporary folder outside this repository, built with SDK 10.0.404 on Windows 11 x64. "Not verified" marks what was read but not run.

## Question

Which versions should `Docs/DEPENDENCIES.md` pin for tests and measurement, working with .NET 10 and Avalonia 12.2.1?

- xUnit v3: which packages, and how `dotnet test` runs them (Microsoft Testing Platform or VSTest).
- Does `Avalonia.Headless.XUnit` 12.2.1 work with xUnit v3, and does it constrain the runner?
- Which BenchmarkDotNet?
- How to check zero allocations in a test (`GC.GetAllocatedBytesForCurrentThread` or something else)?
- What could break in CI on `ubuntu-latest`?

## Short answer

- **xUnit v3 stays on the 3.x line: `xunit.v3.mtp-v2` 3.2.2.** xUnit v3 4.0 (current: 4.0.4, 2026-12-04) breaks the extensibility API, and **no stable `Avalonia.Headless.XUnit` works with it**. With 4.0.4, every `[AvaloniaFact]` fails at discovery with `MissingMethodException` (checked locally). That is the one blocker of this ticket, and it has a way out: support is merged upstream but not released.
- **`dotnet test` runs in Microsoft Testing Platform (MTP) mode**, opted in through `global.json`: `"test": { "runner": "Microsoft.Testing.Platform" }`. With `xunit.v3.mtp-v2` and the .NET 10 SDK, the old VSTest mode is refused with an error (checked locally). No `Microsoft.NET.Test.Sdk` and no `xunit.runner.visualstudio` are needed.
- **`Avalonia.Headless.XUnit` 12.2.1 is built for xUnit v3 3.x** (it depends on `xunit.v3.extensibility.core` >= 3.2.2). It runs under MTP: Avalonia's own repository runs its headless xUnit tests that way at tag 12.2.1. An `[AvaloniaFact]` that renders text with Skia and captures the frame passed locally under MTP mode.
- **BenchmarkDotNet 0.15.8** (2025-11-30), the latest stable. .NET 10 support has been there since 0.15.0. 0.16.0 is still in preview.
- **Zero allocations: `GC.GetAllocatedBytesForCurrentThread()` before and after N cycles, on the same thread, with no `await` in between.** Turn tiered compilation off for the test project that holds the guard (`<TieredCompilation>false</TieredCompilation>`), so the loop runs fully optimised from its first call. Write the loop with no allocation site at all, so the guard passes in Debug and Release alike. It must not rely on .NET 10's JIT stack allocation, which Debug builds never do (measured below).
- **CI on `ubuntu-latest`** (now Ubuntu 26.04) is expected to work with no window and no X server. Give the font manager a default family explicitly (open Avalonia bug with SkiaSharp 3.119.4). Watch two open headless-session races in Avalonia, one of which can make a test vanish silently under MTP.

## 1. xUnit v3 packages and `dotnet test` on .NET 10

### 1.1 The package family

Since 3.2.0, xUnit v3 ships one package per Microsoft Testing Platform choice ([xUnit: Microsoft Testing Platform](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform)):

| Package | 3.x line (last: 3.2.2, 2026-01-14) | 4.x line (last: 4.0.4, 2026-12-04) |
|---|---|---|
| `xunit.v3` | = `xunit.v3.mtp-v1` (MTP v1) | = `xunit.v3.mtp-v2` (MTP v2) |
| `xunit.v3.mtp-v1` | MTP 1.x (>= 1.9.1) | removed: "Support for Microsoft Testing Platform v1 has been removed from package version `4.0.0` onward." |
| `xunit.v3.mtp-v2` | MTP 2.x (>= 2.0.2) | MTP 2.x (>= 2.5.3) |
| `xunit.v3.mtp-off` | no MTP (VSTest only) | no MTP (VSTest only) |

Each of these pulls `xunit.v3.core.*`, `xunit.v3.assert` and `xunit.analyzers` at the matching version (NuGet dependency groups). VSTest support comes separately from `xunit.runner.visualstudio` plus `Microsoft.NET.Test.Sdk`. The xUnit page says they can be dropped "if you rely solely on" MTP.

### 1.2 What the .NET 10 SDK changes

`dotnet test` has two modes ([Testing with 'dotnet test'](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-with-dotnet-test)):

- **VSTest mode**, the default. MTP projects run in it only through `Microsoft.Testing.Platform.MSBuild` and `TestingPlatformDotnetTestSupport`. Microsoft calls this legacy: "The support of running under this mode will be removed in MTP version 2 if run with .NET 10 SDK."
- **MTP mode**, new in the .NET 10 SDK. It is enabled in `global.json`:

  ```json
  "test": {
      "runner": "Microsoft.Testing.Platform"
  }
  ```

  It "is only compatible with MTP version 1.7.0 and later", and "If your test project supports VSTest but does not support MTP, an error will be generated". So every test project of the solution must be an MTP project. A solution is run with `dotnet test` (or `dotnet test --solution X.slnx`), and test-application options such as `--report-trx` no longer need the extra `--`.

The `DOTNET_TEST_RUNNER` environment variable is .NET 11 only; on .NET 10, `global.json` is the switch.

**Checked locally** with `xunit.v3.mtp-v2` 3.2.2 and SDK 10.0.404:

- with the `test` section in `global.json`, `dotnet test` runs the tests in Debug and Release;
- without it, the build fails: `Testing with VSTest target is no longer supported by Microsoft.Testing.Platform on .NET 10 SDK and later. If you use dotnet test, you should opt-in to the new dotnet test experience.` This matches the xUnit 4.0 release notes, which point projects that "see the VSTest error on .NET 10 SDK" to `global.json` ([xUnit v3 4.0.0 release notes](https://xunit.net/releases/v3/4.0.0)).

**Choice: MTP v2 and MTP mode**, not VSTest (`mtp-off` + `xunit.runner.visualstudio`) and not MTP v1 (`xunit.v3` 3.2.2):

- it is where both xUnit (MTP v2 is the 4.x default, v1 is dropped) and the SDK are going, so the later move to xUnit 4 changes only a version number;
- it is exactly what Avalonia runs for its own headless tests at tag 12.2.1: `global.json` has the same `test` section, `Directory.Packages.props` pins `xunit.v3.mtp-v2` 3.2.2, and `tests/Directory.Build.props` sets `UseMicrosoftTestingPlatformRunner` ([global.json at 12.2.1](https://github.com/AvaloniaUI/Avalonia/blob/12.2.1/global.json), [Directory.Packages.props at 12.2.1](https://github.com/AvaloniaUI/Avalonia/blob/12.2.1/Directory.Packages.props), [tests/Directory.Build.props at 12.2.1](https://github.com/AvaloniaUI/Avalonia/blob/12.2.1/tests/Directory.Build.props));
- no `Microsoft.NET.Test.Sdk`, no `xunit.runner.visualstudio`, one runner for the whole solution.

The test projects are executables. The probe set `<OutputType>Exe</OutputType>` explicitly, as the xUnit v3 templates do. `Microsoft.Testing.Platform` resolves to 2.0.2, the lowest version `xunit.v3.core.mtp-v2` 3.2.2 accepts. Nothing forces a higher one.

Useful MTP options for CI ([MTP CLI options](https://learn.microsoft.com/en-us/dotnet/core/testing/microsoft-testing-platform-cli-options)):

- `--timeout <value>[h|m|s]`: a global test execution timeout, to catch hangs.
- `--minimum-expected-tests <n>`: exits with code 9 when fewer tests ran.
- `--report-trx`: needs `Microsoft.Testing.Extensions.TrxReport` in every test project. Otherwise the option is rejected with exit code 5.
- Per-project arguments go through the `TestingPlatformCommandLineArguments` MSBuild property.

## 2. `Avalonia.Headless.XUnit` and xUnit v3

### 2.1 12.2.1 is built for xUnit v3 3.x

`Avalonia.Headless.XUnit` 12.2.1 (2026-12-01) depends on `xunit.v3.extensibility.core` `[3.2.2, )` and `Avalonia.Headless` `[12.2.1, )` (NuGet). Avalonia moved the package to xUnit v3 in 12.0 ([PR #20331 "Update to xunit.v3"](https://github.com/AvaloniaUI/Avalonia/pull/20331)). The xUnit v2 line is not an option for Avalonia 12.

Its source at 12.2.1 subclasses xUnit's runner and discoverer types (`XunitTestCaseRunnerBase`, `XunitTestRunnerBase`, `XunitTestRunnerContext`, `TheoryDiscoverer`, `XunitTestFrameworkExecutor`). It also calls `TestIntrospectionHelper.GetTestCaseDetails` ([src/Headless/Avalonia.Headless.XUnit at 12.2.1](https://github.com/AvaloniaUI/Avalonia/tree/12.2.1/src/Headless/Avalonia.Headless.XUnit)). These are the APIs xUnit 4.0 changed: "Many constructors changed, with old signatures marked obsolete and un-callable". `TheoryDiscoverer.CreateTestCasesForDataRow` and the `GetTestCaseDetails` overloads changed too ([xUnit v3 4.0.0 release notes](https://xunit.net/releases/v3/4.0.0)).

### 2.2 xUnit 4.x fails, and NuGet does not stop it

The dependency has no upper bound, so NuGet restores `Avalonia.Headless.XUnit` 12.2.1 with xUnit 4.x without a warning. **Checked locally** with `xunit.v3.mtp-v2` 4.0.4: the project builds, plain `[Fact]` tests pass, and every `[AvaloniaFact]` fails at discovery:

```
System.MissingMethodException: Method not found: '... Xunit.v3.TestIntrospectionHelper.GetTestCaseDetails(Xunit.Sdk.ITestFrameworkDiscoveryOptions, Xunit.v3.IXunitTestMethod, Xunit.v3.IFactAttribute, System.Object[], System.Nullable`1<Int32>, System.String, System.String)'.
   at Avalonia.Headless.XUnit.AvaloniaFactDiscoverer.CreateTestCase(...)
```

The same failure is reported upstream ([Avalonia #22510](https://github.com/AvaloniaUI/Avalonia/issues/22510), closed as a duplicate of [Avalonia.Headless.Integrations #3](https://github.com/AvaloniaUI/Avalonia.Headless.Integrations/issues/3), still open). An Avalonia maintainer explains that moving the dependency to xUnit 4 would break users who stay on 3. Avalonia does not make breaking changes in minor releases, so in the 12.x line the fix has to work with both versions.

### 2.3 What is moving upstream

- On 2026-12-04 the xUnit and NUnit integrations moved to a new repository, [AvaloniaUI/Avalonia.Headless.Integrations](https://github.com/AvaloniaUI/Avalonia.Headless.Integrations), "No breaking changes, packages still exist and will be updated. But patch versions will get out of sync with the Avalonia main version" ([Avalonia PR #23089](https://github.com/AvaloniaUI/Avalonia/pull/23089)). `Avalonia.Headless` itself stays in the Avalonia repository.
- That repository merged ["Xunit v4 support"](https://github.com/AvaloniaUI/Avalonia.Headless.Integrations/pull/1) on 2026-12-03: "we are packing both `v3 3.x` and `v3 4.x` versions in a single XUnit package, detected compile time". Its `Directory.Packages.props` now allows `xunit.v3.extensibility.core` `[3.2.2, 5.0.0)`, and it builds against Avalonia 12.0.0 as the minimum ([Directory.Build.props](https://github.com/AvaloniaUI/Avalonia.Headless.Integrations/blob/main/Directory.Build.props)). **No stable package has come out of it yet**: no tag, no release, only nightly `12.3.999-cibuild…-alpha` packages on Avalonia's nightly feed.
- For the 12.2 line, Avalonia added an upper bound `[3.2.2, 4.0.0)` to the xUnit dependency on 2026-12-08 ([PR #23149](https://github.com/AvaloniaUI/Avalonia/pull/23149), branch `release/12.2`). It is not in 12.2.1. A later 12.2.x would make NuGet refuse the broken combination instead of failing at run time.

**Consequence:** pin `xunit.v3.mtp-v2` 3.2.2 now. Move to 4.x in one step when a stable `Avalonia.Headless.XUnit` from the integrations repository supports it, and watch [Avalonia.Headless.Integrations #3](https://github.com/AvaloniaUI/Avalonia.Headless.Integrations/issues/3). If a bot such as Dependabot updates packages, it must ignore `xunit.v3*` 4.x until then.

### 2.4 Setting up the view tests

From the [Avalonia headless xUnit docs](https://docs.avaloniaui.net/docs/testing/headless-xunit) and the `Avalonia.Headless` source at 12.2.1:

- one `[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]` per test project, whose `BuildAvaloniaApp()` returns `AppBuilder.Configure<App>()…UseHeadless(…)`; the application needs a theme (`FluentTheme`);
- `[AvaloniaFact]` and `[AvaloniaTheory]` instead of `[Fact]` and `[Theory]`; they run the test on the Avalonia UI thread;
- isolation is `PerTest` by default (a new `Application` and dispatcher per test). `[assembly: AvaloniaTestIsolation(AvaloniaTestIsolationLevel.PerAssembly)]` shares them; it is faster, but the docs warn that state is shared and that "Concurrent test execution is not supported";
- **to capture rendered frames with Skia** (architecture.md: "captures rendered frames with Skia"), the builder must call `.UseSkia()` and pass `new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }`. Otherwise `GetLastRenderedFrame` throws `NotSupportedException` ([HeadlessWindowExtensions.cs at 12.2.1](https://github.com/AvaloniaUI/Avalonia/blob/12.2.1/src/Headless/Avalonia.Headless/HeadlessWindowExtensions.cs), [AvaloniaHeadlessPlatform.cs at 12.2.1](https://github.com/AvaloniaUI/Avalonia/blob/12.2.1/src/Headless/Avalonia.Headless/AvaloniaHeadlessPlatform.cs)). `window.CaptureRenderedFrame()` ticks the render timer and returns a `WriteableBitmap`. The test project then references `Avalonia.Skia` (it comes transitively through `Avalonia.Desktop` too).

**Checked locally** under MTP mode: a test project with `xunit.v3.mtp-v2` 3.2.2, `Avalonia.Headless.XUnit`, `Avalonia.Skia`, `Avalonia.Themes.Fluent` and `Avalonia.Fonts.Inter` 12.2.1. It used `.UseSkia().WithInterFont().With(new FontManagerOptions { DefaultFamilyName = "fonts:Inter#Inter" })` and `UseHeadlessDrawing = false`. An `[AvaloniaFact]` showed a window with a `TextBlock`, captured a 200-pixel-wide frame and passed. An `[AvaloniaTheory]` with two rows checked `Dispatcher.UIThread.CheckAccess()` and passed.

## 3. BenchmarkDotNet

- **0.15.8** (2025-11-30) is the latest stable release; [0.16.0-preview.2](https://github.com/dotnet/BenchmarkDotNet/releases/tag/v0.16.0-preview.2) (2026-09-23) is a preview ([releases](https://github.com/dotnet/BenchmarkDotNet/releases)). MIT.
- .NET 10 has been supported since [0.15.0](https://github.com/dotnet/BenchmarkDotNet/releases/tag/v0.15.0): "Added `RuntimeMoniker.Net10`, `NativeAot10`, and `Mono10` with full toolchain support". 0.15.8 targets `netstandard2.0`, `net6.0` and `net8.0`, all usable from a `net10.0` console project.
- No open BenchmarkDotNet issue mentions a .NET 10 incompatibility (GitHub search, 2026-12-13).
- `RetroComputer.Benchmarks` stays a console project run by hand in Release (architecture.md). It is not a test project, so the MTP switch in `global.json` does not concern it. `[MemoryDiagnoser]` reports allocated bytes per operation, a useful cross-check of the CI guard below.

Not verified: running a BenchmarkDotNet 0.15.8 benchmark with SDK 10.0.404 (no benchmark was run).

## 4. Asserting zero allocations

### 4.1 The counter

`GC.GetAllocatedBytesForCurrentThread()` "returns the total number of bytes allocated on the managed heap during the lifetime of a thread", excluding native allocations, and "is most useful … for measuring the difference in memory allocation between time intervals" ([Microsoft Learn](https://learn.microsoft.com/en-us/dotnet/api/system.gc.getallocatedbytesforcurrentthread)). It suits the guard because:

- it is per thread, so tests that xUnit runs in parallel on other threads do not pollute it (unlike `GC.GetTotalAllocatedBytes`, which is process-wide);
- the difference between two reads covers exactly the code in between, provided it all runs on that thread. So the measured section must be synchronous: no `await`, which could resume on another thread.

The pattern: build the machine (recompilation allocates, by design), run a short warm-up, read the counter, run N cycles, read it again, assert the difference is 0.

### 4.2 JIT caveats, measured

Microsoft Learn on tiered compilation: quick-JIT code (tier 0) is compiled "without optimizations" and "may use more stack space, allocate more memory, and run slower". Tiering to optimised code happens "in the background" ([Compilation config settings](https://learn.microsoft.com/en-us/dotnet/core/runtime-config/compilation)). .NET 10's JIT stack-allocates small arrays and non-escaping delegates when it can prove they do not escape ([What's new in .NET 10 runtime: stack allocation](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-10/runtime#stack-allocation)). This is an optimisation, so only optimised code gets it.

**Checked locally**, xUnit 3.2.2 on .NET 10, with a non-inlined `Step(int x)` that builds `int[] tmp = { x, x + 1, x + 2 }` and sums it. This allocation site can be stack-allocated:

| Build | Runtime setting | First 10 calls | 100,000 calls after warm-up |
|---|---|---|---|
| Debug | default | 400 bytes | 4,000,000 bytes |
| Debug | `DOTNET_TieredCompilation=0` | 400 bytes | 4,000,000 bytes |
| Release | default, 50,000 warm-up calls then 0.5 s | 424 bytes | 4,000,000 bytes |
| Release | default, 20,000 calls spread over 3 s | 424 bytes | 0 |
| Release | `DOTNET_TieredCompilation=0` | 0 | 0 |

A loop with no allocation site (array reads and writes only) measured 0 in Debug and Release.

What follows for the guard:

- **Do not rely on escape analysis.** A Debug build heap-allocates every `new`, whatever the JIT setting, so a loop that is allocation-free only thanks to stack allocation fails the guard under a plain `dotnet test` (Debug). That matches the AGENTS.md rule "allocation-free" literally: no allocation site in the loop.
- **Turn tiered compilation off in the guard's test project** (`<TieredCompilation>false</TieredCompilation>`, written into that test application's runtimeconfig). Otherwise the result depends on when the background tier-up finishes. Here 50,000 calls were not enough, which makes a flaky test. With it off, every method is fully optimised on its first call, so a short warm-up only covers type loading and static constructors. This setting is for the test process only; the game keeps the default.
- **Run CI's `dotnet test` in Release too** (`-c Release`), so the guard sees the code the player runs. With an allocation-free loop, Debug and Release agree.

## 5. CI on `ubuntu-latest`

- **`ubuntu-latest` is Ubuntu 26.04** (image 20261129, [runner-images README](https://github.com/actions/runner-images), [Ubuntu 26.04 image](https://github.com/actions/runner-images/blob/main/images/ubuntu/Ubuntu2604-Readme.md)). It ships .NET SDK 10.0.404 among others. `actions/setup-dotnet` with `global-json-file` is still the way to get the pinned SDK (DEPENDENCIES.md). Not verified: that `setup-dotnet` ignores the extra `test` section in `global.json`. Avalonia's own `global.json` carries one, which suggests no problem.
- **No display needed.** The headless platform replaces windowing (`UseHeadless` registers its own windowing subsystem). Skia draws into memory, so neither X11 nor `xvfb` is involved.
- **Native libraries.** `Avalonia.Skia` 12.2.1 pulls `SkiaSharp` and `SkiaSharp.NativeAssets.Linux` 3.119.4. `Avalonia.Headless` pulls `HarfBuzzSharp.NativeAssets.Linux` 8.3.1.3. The standard Linux SkiaSharp build depends on Fontconfig: the `NoDependencies` variant's description lists Fontconfig as its only excluded dependency ([SkiaSharp.NativeAssets.Linux.NoDependencies](https://www.nuget.org/packages/SkiaSharp.NativeAssets.Linux.NoDependencies/3.119.4)). The runner image ships Chrome, Chromium and Firefox, which need Fontconfig, so it is very likely present. Not verified on a runner. If `libSkiaSharp` fails to load there, install `libfontconfig1` in the workflow.
- **Fonts.** Do not depend on system fonts. Embed Inter (`Avalonia.Fonts.Inter`, `.WithInterFont()`) and set the default family explicitly with `.With(new FontManagerOptions { DefaultFamilyName = "fonts:Inter#Inter" })`. This also works around an open bug: with SkiaSharp 3.119.4, `SKTypeface.Default.FamilyName` can read freed memory. A headless session builds a font manager per test, so one random test then fails with `Could not create glyphTypeface`. With the family name given, the reporter measured 0 failures in 366,869 font managers ([Avalonia #23023](https://github.com/AvaloniaUI/Avalonia/issues/23023), open). The SkiaSharp fix is only in SkiaSharp 4.x. A maintainer says Avalonia 12.2 is compatible with SkiaSharp 4.x, but that path was not checked here.
- **Headless session races, open upstream.**
  - [Avalonia #22021](https://github.com/AvaloniaUI/Avalonia/issues/22021): a background `Dispatcher.UIThread.Post` left over from an earlier test can take the UI thread while the next `PerTest` session starts, and the setup throws `VerifyAccess`. Seen on Linux and Windows CI with 12.1.x and `xunit.v3.mtp-v2` 3.2.2. A December 2026 comment reports that under MTP the failing test is **dropped silently**: it is absent from the console, the count and the TRX report, and `dotnet test` exits 0. Only `--diagnostic` keeps the trace. A commenter says the relevant files are unchanged in 12.2.0.
  - [Avalonia #21467](https://github.com/AvaloniaUI/Avalonia/issues/21467): an intermittent hang of the headless xUnit test host.

  Mitigations: in view tests, never post to the dispatcher from pool threads that outlive the test. In CI, pass `--timeout` (a hang becomes a failure) and `--minimum-expected-tests` per view-test project (a vanished test shows up as a lower count only if it brings the count under the minimum). A stronger guard compares the discovered tests (`--list-tests`) with the TRX results.
- **Sound** is covered in [avalonia-audio.md](avalonia-audio.md) (`SDL_AUDIO_DRIVER=dummy`, memory mixer).

## Proposed pins

In the format of `Docs/DEPENDENCIES.md`. The cells are written in French, like that file, so the rows can be pasted in as they are. The Avalonia row of `DEPENDENCIES.md` already covers `Avalonia.Headless.XUnit` 12.2.1; the proposal adds `Avalonia.Skia` to it.

| Component | Pin | Where |
|---|---|---|
| .NET SDK, et `dotnet test` en mode Microsoft Testing Platform (`"test": { "runner": "Microsoft.Testing.Platform" }`) | 10.0.404, plus récent dans .NET 10 accepté | `global.json` |
| Avalonia (et Avalonia.Desktop, Avalonia.Skia, Avalonia.Themes.Fluent, Avalonia.Fonts.Inter, Avalonia.Headless.XUnit) | 12.2.1 | [nuget.org](https://www.nuget.org/packages/Avalonia/12.2.1), dans les projets |
| xunit.v3.mtp-v2 (xUnit v3 sur MTP v2 ; amène xunit.v3.assert 3.2.2, xunit.analyzers, Microsoft.Testing.Platform 2.0.2). Rester en 3.x : Avalonia.Headless.XUnit 12.2.1 échoue avec xUnit 4.x | 3.2.2 | [nuget.org](https://www.nuget.org/packages/xunit.v3.mtp-v2/3.2.2), dans les projets `tests/` |
| Microsoft.Testing.Extensions.TrxReport (seulement si la CI garde un rapport TRX, dans chaque projet de test) | 2.0.2 | [nuget.org](https://www.nuget.org/packages/Microsoft.Testing.Extensions.TrxReport/2.0.2), dans les projets `tests/` |
| BenchmarkDotNet | 0.15.8 | [nuget.org](https://www.nuget.org/packages/BenchmarkDotNet/0.15.8), dans `RetroComputer.Benchmarks` |

Not pinned, on purpose: `Microsoft.NET.Test.Sdk` and `xunit.runner.visualstudio` (VSTest only), the `xunit.v3` meta-package (MTP v1 in 3.x), `xunit.v3.mtp-v1`.

Settings that go with the pins (for the implementation tickets, not `DEPENDENCIES.md`):

- `<OutputType>Exe</OutputType>` in each test project;
- `<TieredCompilation>false</TieredCompilation>` in the test project that holds the zero-allocation guard;
- the view test builder: `.UseSkia().WithInterFont().With(new FontManagerOptions { DefaultFamilyName = "fonts:Inter#Inter" }).UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })`;
- CI: `dotnet test -c Release -- --timeout <value>`.

**Upgrade path:** when a stable `Avalonia.Headless.XUnit` from Avalonia.Headless.Integrations supports xUnit v3 4.x, move `xunit.v3.mtp-v2` to the then-current 4.x in the same change, and re-run the view tests.

## Not verified

- Anything on a Linux runner: Fontconfig presence, Skia and HarfBuzz loading, the races above. Everything local ran on Windows 11 x64.
- `actions/setup-dotnet` with a `global.json` that has a `test` section.
- A BenchmarkDotNet 0.15.8 run on SDK 10.0.404.
- The nightly `Avalonia.Headless.XUnit` 12.3.999 packages with xUnit 4.x.
- SkiaSharp 4.x with Avalonia 12.2.1.
- Visual Studio or Rider Test Explorer with MTP-only test projects.

## Sources

- This repository: `Docs/architecture.md` (section "Tests"), `Docs/DEPENDENCIES.md`, `AGENTS.md`, `global.json`.
- xUnit: [Microsoft Testing Platform support](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform), [v3 4.0.0 release notes](https://xunit.net/releases/v3/4.0.0); NuGet [xunit.v3](https://www.nuget.org/packages/xunit.v3), [xunit.v3.mtp-v2](https://www.nuget.org/packages/xunit.v3.mtp-v2), [xunit.v3.mtp-off](https://www.nuget.org/packages/xunit.v3.mtp-off), [xunit.v3.mtp-v1](https://www.nuget.org/packages/xunit.v3.mtp-v1), [xunit.v3.extensibility.core](https://www.nuget.org/packages/xunit.v3.extensibility.core), [xunit.runner.visualstudio](https://www.nuget.org/packages/xunit.runner.visualstudio).
- Microsoft Learn: [Testing with 'dotnet test'](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-with-dotnet-test), [MTP CLI options](https://learn.microsoft.com/en-us/dotnet/core/testing/microsoft-testing-platform-cli-options), [GC.GetAllocatedBytesForCurrentThread](https://learn.microsoft.com/en-us/dotnet/api/system.gc.getallocatedbytesforcurrentthread), [Compilation config settings](https://learn.microsoft.com/en-us/dotnet/core/runtime-config/compilation), [What's new in .NET 10 runtime](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-10/runtime); NuGet [Microsoft.Testing.Platform](https://www.nuget.org/packages/Microsoft.Testing.Platform), [Microsoft.Testing.Extensions.TrxReport](https://www.nuget.org/packages/Microsoft.Testing.Extensions.TrxReport), [Microsoft.NET.Test.Sdk](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk).
- Avalonia: [headless xUnit docs](https://docs.avaloniaui.net/docs/testing/headless-xunit); source at tag 12.2.1: [Avalonia.Headless.XUnit](https://github.com/AvaloniaUI/Avalonia/tree/12.2.1/src/Headless/Avalonia.Headless.XUnit), [Avalonia.Headless](https://github.com/AvaloniaUI/Avalonia/tree/12.2.1/src/Headless/Avalonia.Headless), [global.json](https://github.com/AvaloniaUI/Avalonia/blob/12.2.1/global.json), [Directory.Packages.props](https://github.com/AvaloniaUI/Avalonia/blob/12.2.1/Directory.Packages.props), [tests/Directory.Build.props](https://github.com/AvaloniaUI/Avalonia/blob/12.2.1/tests/Directory.Build.props); pull requests [#20331](https://github.com/AvaloniaUI/Avalonia/pull/20331), [#23089](https://github.com/AvaloniaUI/Avalonia/pull/23089), [#23090](https://github.com/AvaloniaUI/Avalonia/pull/23090), [#23149](https://github.com/AvaloniaUI/Avalonia/pull/23149), [#22222](https://github.com/AvaloniaUI/Avalonia/pull/22222); issues [#22510](https://github.com/AvaloniaUI/Avalonia/issues/22510), [#22021](https://github.com/AvaloniaUI/Avalonia/issues/22021), [#21467](https://github.com/AvaloniaUI/Avalonia/issues/21467), [#23023](https://github.com/AvaloniaUI/Avalonia/issues/23023); NuGet [Avalonia.Headless.XUnit](https://www.nuget.org/packages/Avalonia.Headless.XUnit/12.2.1), [Avalonia.Headless](https://www.nuget.org/packages/Avalonia.Headless/12.2.1), [Avalonia.Skia](https://www.nuget.org/packages/Avalonia.Skia/12.2.1).
- Avalonia.Headless.Integrations: [repository and README](https://github.com/AvaloniaUI/Avalonia.Headless.Integrations), [PR #1 "Xunit v4 support"](https://github.com/AvaloniaUI/Avalonia.Headless.Integrations/pull/1), [issue #3](https://github.com/AvaloniaUI/Avalonia.Headless.Integrations/issues/3), [Directory.Build.props](https://github.com/AvaloniaUI/Avalonia.Headless.Integrations/blob/main/Directory.Build.props), [Directory.Packages.props](https://github.com/AvaloniaUI/Avalonia.Headless.Integrations/blob/main/Directory.Packages.props).
- BenchmarkDotNet: [releases](https://github.com/dotnet/BenchmarkDotNet/releases), [v0.15.0](https://github.com/dotnet/BenchmarkDotNet/releases/tag/v0.15.0), [v0.15.8](https://github.com/dotnet/BenchmarkDotNet/releases/tag/v0.15.8); NuGet [BenchmarkDotNet](https://www.nuget.org/packages/BenchmarkDotNet/0.15.8).
- SkiaSharp: NuGet [SkiaSharp.NativeAssets.Linux](https://www.nuget.org/packages/SkiaSharp.NativeAssets.Linux/3.119.4), [SkiaSharp.NativeAssets.Linux.NoDependencies](https://www.nuget.org/packages/SkiaSharp.NativeAssets.Linux.NoDependencies/3.119.4).
- GitHub Actions: [runner-images README](https://github.com/actions/runner-images), [Ubuntu 26.04 image](https://github.com/actions/runner-images/blob/main/images/ubuntu/Ubuntu2604-Readme.md).
