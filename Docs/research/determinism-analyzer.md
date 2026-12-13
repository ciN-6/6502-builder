# Determinism analyzer: our own, or BannedApiAnalyzers?

Research for ticket #52 (child of map #44). Researched on 2026-12-13.

Analyzer behaviour comes from the source of `Microsoft.CodeAnalysis.BannedApiAnalyzers` in `dotnet/roslyn` at commit [`244bb3e`](https://github.com/dotnet/roslyn/tree/244bb3e494d376a6e79b555a87354ef3a4ed1138/src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers), read on that date. Package versions, dates and file lists come from the NuGet API. Compiler versions inside the installed SDKs were read from `Roslyn\bincore\Microsoft.CodeAnalysis.dll` on this machine. "Not verified" marks what was read but not run.

## Question

`RetroComputer.Analyzers` must forbid, in parts and in the engine (`RetroComputer.Simulation`), six things: unseeded randomness, wall-clock time, files, network, threads and mutable static state (`Docs/architecture.md`, ADR-0006). It applies to every mod, `core` included, and mods are built outside the solution: the contract, the analyzer and a `dotnet new` template ship in the game's `modding/` folder, with no NuGet package, and the template finds the game through the MSBuild property `GameDir`.

- What does `Microsoft.CodeAnalysis.BannedApiAnalyzers`, driven by a `BannedSymbols.txt`, already cover?
- What is left to write by hand?
- How is an analyzer, with its ban list, delivered and applied to a mod built outside the solution?
- Which versions work with the .NET 10 SDK and the Roslyn it carries?

## Short answer

BannedApiAnalyzers covers **five of the six** bans well: it flags any *use* of a banned type, member or namespace (calls, `new`, property, field and event access, operators, conversions, `typeof`, attributes, base types, generic arguments). It cannot express the sixth, **mutable static state**, because that is about *declarations*, not about using an API. It also has **no allow-list**: banning `N:System.Threading` bans `CancellationToken` and `Interlocked` too, and banning `N:System.IO` bans `MemoryStream`.

**Recommendation: write our own `RetroComputer.Analyzers`, one DLL, using the same technique as BannedApiAnalyzers but with the ban list embedded in the DLL.** Microsoft does exactly this for its own rule RS1035 ("do not use APIs banned for analyzers"): `Microsoft.CodeAnalysis.Analyzers` compiles the BannedApiAnalyzers engine together with an embedded `AnalyzerBannedSymbols.txt`, which bans `System.IO.File`, `System.Environment` and `System.Random` in analyzers, the last with the message "Analyzers should be deterministic". Our DLL holds:

1. **A ban rule**: an embedded list in the documentation-ID format of `BannedSymbols.txt` (`T:`, `M:`, `P:`, `F:`, `E:`, `N:`), resolved with Roslyn's public `DocumentationCommentId.GetSymbolsForDeclarationId`, checked on the same operations as BannedApiAnalyzers, **plus an allow-list** so whole namespaces can be banned with a few exceptions.
2. **A mutable-static rule**, written by hand (no Microsoft rule covers it; CA2211 only flags *visible* static fields).
3. Severity **Error** by default, our own diagnostic IDs, and messages that name the contract's replacement ("use the simulated time from the context").

It ships as one file, `modding/RetroComputer.Analyzers.dll`, and one MSBuild file, `modding/RetroComputer.Mod.targets`, that the template's `.csproj` imports through `$(GameDir)`. The targets file adds the contract reference and the `Analyzer` item; a game update can change the wiring without anyone editing a mod's project. In the solution, `RetroComputer.Simulation` and `mods/core` get the same DLL through a `ProjectReference` with `OutputItemType="Analyzer"`, so `core` is checked by exactly what a mod is checked by (ADR-0006).

**Compile the analyzer against `Microsoft.CodeAnalysis.CSharp` 5.0.0**, the floor of every .NET 10 SDK band and Visual Studio 18.0. The SDKs on this machine run newer compilers (10.0.300: Roslyn 5.6.0; 10.0.404: Roslyn 5.9.0), and a newer compiler loads an analyzer built against an older Roslyn. The reverse fails with warning CS9057 and the analyzer does not run.

## 1. What BannedApiAnalyzers is today

- **Package**: [`Microsoft.CodeAnalysis.BannedApiAnalyzers`](https://www.nuget.org/packages/Microsoft.CodeAnalysis.BannedApiAnalyzers), MIT. Latest stable **5.6.0**, published 2026-07-02 (5.0.0 and 5.3.0 were published the same day; 4.14.0 is unlisted). Before that, the line was 3.3.4 stable and a long run of 3.11 betas.
- **Repository**: `dotnet/roslyn-analyzers` was archived in November 2026. Its README says every analyzer except NetAnalyzers moved into `dotnet/roslyn`; BannedApiAnalyzers now lives in [`src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers`](https://github.com/dotnet/roslyn/tree/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers).
- **Not in the SDK**: the .NET 10.0.404 SDK ships only the NetAnalyzers DLLs in `Sdks\Microsoft.NET.Sdk\analyzers`. BannedApiAnalyzers must be added by hand.
- **Built against Roslyn 4.12.0**: the project references `Microsoft.CodeAnalysis.Common` at `$(MicrosoftCodeAnalysisVersionForAnalyzers)`, which is 4.12.0 in `eng/Versions.props` on `main`. Any .NET 10 compiler can load it.
- **Package content** (5.6.0): `analyzers/dotnet/cs/Microsoft.CodeAnalysis.BannedApiAnalyzers.dll`, `analyzers/dotnet/cs/Microsoft.CodeAnalysis.CSharp.BannedApiAnalyzers.dll`, resource satellites, `buildTransitive/*.props|.targets`, rulesets and editorconfigs. Using it without NuGet means copying the two C# DLLs (and the satellites, for translated messages) into `modding/` and referencing them as `Analyzer` items.
- **Rules**: RS0030 "Do not use banned APIs" (Warning by default), RS0031 duplicate entry (Warning), RS0035 belongs to `RestrictedInternalsVisibleTo` (Error). The package readme also calls RS0035 an "unresolved entry" rule, which the code contradicts: an entry that resolves to no symbol is silently ignored (see `BanFileEntry` below).

### How it finds the list

`ReadBannedApis` reads every `AdditionalFiles` item whose name starts with `BannedSymbols.` and ends in `.txt` ([SymbolIsBannedAnalyzer.cs, lines 53-74](https://github.com/dotnet/roslyn/blob/244bb3e494d376a6e79b555a87354ef3a4ed1138/src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers/Core/SymbolIsBannedAnalyzer.cs#L53-L74)). Each line is a documentation-comment ID, optionally followed by `;` and a message that is appended to the diagnostic; `//` starts a comment ([Help.md](https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers/BannedApiAnalyzers.Help.md)). IDs are resolved with `DocumentationCommentId.GetSymbolsForDeclarationId` against the compilation; an unresolved ID gives an empty symbol list and no diagnostic ([SymbolIsBannedAnalyzerBase.cs, lines 478-531](https://github.com/dotnet/roslyn/blob/244bb3e494d376a6e79b555a87354ef3a4ed1138/src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers/Core/SymbolIsBannedAnalyzerBase.cs#L478-L531)). A typo in the list therefore bans nothing, silently.

### What it checks

From [SymbolIsBannedAnalyzerBase.cs](https://github.com/dotnet/roslyn/blob/244bb3e494d376a6e79b555a87354ef3a4ed1138/src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers/Core/SymbolIsBannedAnalyzerBase.cs):

| Checked | How (line numbers in the file above) |
|---|---|
| `new T(...)` | constructor and type (`ObjectCreation`, L81-167) |
| Method calls, including extension methods | target method and its containing type (`Invocation`) |
| Field, property, event and method-group references | member and containing type (`FieldReference`, `PropertyReference`, `EventReference`, `MethodReference`) |
| Arrays, `&x`, user-defined operators and conversions, `++`/`--`, `typeof` | the type or the operator method |
| Generic arguments, array element types, pointer targets | recursively (`VerifyTypeArguments`, L383-416) |
| Base types and implemented interfaces | syntax action on base lists (L179-187) |
| Attributes on assembly, module, types and members | only when a banned name ends in `Attribute` (`ShouldAnalyzeAttributes`, L213-246) |
| XML doc `cref`s | syntax action (L169-177) |
| Overrides | a call to an override is flagged if the base member is banned (`GetSymbolAndOverridenSymbols`, L435-447) |
| Nested types | a banned type bans its nested types (`VerifyType` walks `ContainingType`, L325-366) |
| **Namespaces** | `N:X` bans every type in `X` **and in every child namespace** (`GetContainingNamespaces` walks up to the global namespace, L369-380) |
| Generated code | analysed too, unless `dotnet_banned_api_analyzer.exclude_generated_code = true` (L24) |

What it does **not** check:

- **Declarations by themselves.** A field `Stopwatch _sw;`, a parameter, a local or a return type of a banned type is not flagged; only its use is. `async Task M()` is not flagged by its signature.
- **Implicit calls** that are not in the operation list above: `await` (`IAwaitOperation`), `foreach` and `using` patterns, `lock`, `dynamic` invocations.
- **Exceptions to a ban.** `IsBannedSymbol` is a plain lookup (L191-211): there is no way to ban `N:System.Threading` but keep `System.Threading.CancellationToken`.
- **Anything that is not a symbol use**: mutable static state, reflection by string (`Type.GetType("System.IO.File")`), the order of a `Dictionary`.

## 2. The six bans, one by one

| Ban | BannedApiAnalyzers alone | Notes |
|---|---|---|
| Unseeded randomness | **Yes**, by type and member | `T:System.Random` (or only `M:System.Random.#ctor` and `P:System.Random.Shared`), `T:System.Security.Cryptography.RandomNumberGenerator`, `M:System.Guid.NewGuid`, `M:System.Guid.CreateVersion7`. Also `T:System.HashCode`: it "uses a statically initialized random seed", so its hashes are only deterministic within one process ([HashCode](https://learn.microsoft.com/en-us/dotnet/api/system.hashcode)), and `string.GetHashCode()`, which "may return different hash codes" on two runs of the same program ([String.GetHashCode](https://learn.microsoft.com/en-us/dotnet/api/system.string.gethashcode)). |
| Wall-clock time | **Yes** | `P:System.DateTime.Now`, `UtcNow`, `Today`; `P:System.DateTimeOffset.Now`, `UtcNow`; `P:System.Environment.TickCount`, `TickCount64`; `T:System.Diagnostics.Stopwatch`; `P:System.TimeProvider.System`. |
| Files | **Partly** | `N:System.IO` bans `MemoryStream`, `Stream`, `BinaryReader` too, with no exception possible. Without the namespace, every type must be listed (`File`, `Directory`, `FileInfo`, `DirectoryInfo`, `FileStream`, `Path`, `DriveInfo`, `FileSystemWatcher`, the path constructors of `StreamReader`/`StreamWriter`, ...), plus `T:System.Console` and `T:System.Environment`. |
| Network | **Yes** | `N:System.Net` (child namespaces included: `Http`, `Sockets`, ...). |
| Threads | **Partly** | `N:System.Threading` also bans `CancellationToken`, `Interlocked`, `Volatile` and all of `System.Threading.Tasks`. Add `N:System.Timers`, `T:System.ThreadStaticAttribute`, `T:System.Diagnostics.Process`. `await` on an already-obtained task is not caught, but obtaining it (`Task.Run`, `Task.Delay`) is. |
| Mutable static state | **No** | A declaration rule; nothing in BannedApiAnalyzers looks at declarations. See section 3. |

`Random(int seed)` is deterministic for a given seed, but the docs warn that a seeded sequence may differ "if run on different versions of .NET" ([System.Random remarks](https://learn.microsoft.com/en-us/dotnet/fundamentals/runtime-libraries/system-random)). The contract already gives parts a source drawn from the game's **Seed**, so banning the whole `System.Random` type is simpler and loses nothing.

Loopholes worth closing in the same list, since mods are trusted but the analyzer should catch accidents: `N:System.Reflection`, `M:System.Type.GetType(System.String)`, `T:System.Activator`, `T:System.Runtime.InteropServices.DllImportAttribute`, `T:System.Runtime.InteropServices.LibraryImportAttribute`, `T:System.Runtime.InteropServices.NativeLibrary`, `T:System.GC`, `T:System.AppDomain`. The template should also leave `AllowUnsafeBlocks` off.

## 3. What must be written by hand

### Mutable static state

No shipped rule does this. [CA2211](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/quality-rules/ca2211) flags only "a public or protected static field [that] is not constant nor is it read-only"; a `private static int` passes, and the rule is only a suggestion by default in .NET 10. The FxCop rule CA2104 ("do not declare read-only mutable reference types") has no page in the current .NET analyzer docs (404).

A symbol action on fields, properties and events catches it. Proposed rule, one diagnostic:

- a `static` field that is neither `const` nor `readonly`;
- a `static` property with a setter (auto-property or not) and a `static` field-like event;
- a `static readonly` field whose type is not known to be immutable: arrays (`static readonly byte[] Opcodes` can be written element by element), `List<T>`, `Dictionary<,>`, and any class with settable state. Allowed: primitives, enums, `string`, `readonly struct`s, `ImmutableArray<T>` and the other `System.Collections.Immutable` types, `FrozenDictionary<,>`/`FrozenSet<>`, and delegates. Everything else gets the diagnostic, with a suppression attribute or comment for the rare justified case;
- `[ThreadStatic]` fields (already covered by banning the attribute).

The CPU's opcode table in `core` is the obvious first customer: `ImmutableArray<T>` or a `static ReadOnlySpan<byte> Table => [...]` property keeps it static, immutable and allocation-free on the hot path.

### A ban list with exceptions

If we write our own ban rule, the namespace check walks up the containing namespaces exactly like BannedApiAnalyzers, and checks an allow-list first: `N:System.Threading` banned, `T:System.Threading.CancellationToken` allowed; `N:System.IO` banned, `T:System.IO.MemoryStream`, `T:System.IO.BinaryReader`, `T:System.IO.BinaryWriter`, `T:System.IO.Stream` allowed if the contract ever hands parts a stream. Microsoft's own analyzer rule RS1035 shows the shape: `SymbolIsBannedInAnalyzersAnalyzer` subclasses `SymbolIsBannedAnalyzerBase` and reads `AnalyzerBannedSymbols.txt` from an embedded resource ([SymbolIsBannedInAnalyzersAnalyzer.cs](https://github.com/dotnet/roslyn/blob/244bb3e494d376a6e79b555a87354ef3a4ed1138/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/Core/MetaAnalyzers/SymbolIsBannedInAnalyzersAnalyzer.cs), [AnalyzerBannedSymbols.txt](https://github.com/dotnet/roslyn/blob/244bb3e494d376a6e79b555a87354ef3a4ed1138/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/Core/AnalyzerBannedSymbols.txt)). That base class is MIT but pulls in Roslyn's internal `Analyzer.Utilities` shared sources, so linking it is heavier than rewriting the ~200 lines we need: one operation action over the kinds listed in section 1, one base-list syntax action, one attribute symbol action, and `DocumentationCommentId.GetSymbolsForDeclarationId` to resolve the embedded list. Unlike BannedApiAnalyzers, our rule should **report an entry that resolves to nothing** in its own tests, so a typo cannot silently unban an API.

## 4. Delivering it to a mod built outside the solution

### What the compiler needs

The SDK's `Microsoft.CSharp.Core.targets` (10.0.404) passes `@(Analyzer)` to the compiler as `Analyzers`, `@(AdditionalFiles)` as `AdditionalFiles`, and `@(EditorConfigFiles)` (which receives the `GlobalAnalyzerConfigFiles` items) as `AnalyzerConfigFiles`. So a project outside any solution needs only items, no package:

- `Analyzer` for the DLL;
- `AdditionalFiles` for a `BannedSymbols.txt`, if BannedApiAnalyzers were used;
- `GlobalAnalyzerConfigFiles` for a `.globalconfig` with `is_global = true` and `dotnet_diagnostic.RS0030.severity = error`, if BannedApiAnalyzers were used, since RS0030 is only a warning ([Configuration files](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/configuration-files)). Command-line `-nowarn`/`-warnaserror` always override it.

With our own analyzer, the descriptors default to `Error` and the list is inside the DLL: only the `Analyzer` item is needed.

### Proposed layout

```
<game>/modding/
  RetroComputer.Modding.dll
  RetroComputer.Modding.xml           IntelliSense
  RetroComputer.Modding.Testing.dll
  RetroComputer.Analyzers.dll
  RetroComputer.Mod.targets           the wiring, imported by every mod
  template/                           .template.config/template.json + the mod project
```

`RetroComputer.Mod.targets` (sketch):

```xml
<Project>
  <ItemGroup>
    <Reference Include="RetroComputer.Modding">
      <HintPath>$(GameDir)/modding/RetroComputer.Modding.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Analyzer Include="$(GameDir)/modding/RetroComputer.Analyzers.dll" />
  </ItemGroup>
</Project>
```

The template's project:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <GameDir Condition="'$(GameDir)' == ''">GAME_DIR</GameDir>
  </PropertyGroup>
  <Import Project="$(GameDir)/modding/RetroComputer.Mod.targets" />
</Project>
```

- **`GameDir` from the template.** A `template.json` parameter symbol becomes a CLI option (`dotnet new retromod --GameDir "C:\Games\6502 Builder"`) and its `replaces` value substitutes `GAME_DIR` in the files ([.NET templates for authors](https://learn.microsoft.com/en-us/dotnet/core/tools/custom-templates)). A `bind` symbol with `"binding": "env:RETROCOMPUTER_GAMEDIR"` can read an environment variable instead ([Bind symbols](https://github.com/dotnet/templating/wiki/Binding-and-project-context-evaluation)).
- **`GameDir` at build time.** Every environment variable with a valid property name is an MSBuild property, and the `Condition="'$(GameDir)' == ''"` default lets an environment variable `GameDir`, or `dotnet build -p:GameDir=...`, win over the templated path ([Environment variables in a build](https://learn.microsoft.com/en-us/visualstudio/msbuild/how-to-use-environment-variables-in-a-build)). A modder who moves the game changes one value.
- **Installing the template.** `dotnet new install <GameDir>/modding/template/` installs from a folder; `dotnet new uninstall` with the same path removes it ([.NET templates for authors](https://learn.microsoft.com/en-us/dotnet/core/tools/custom-templates)). No `.nupkg` needed.
- **`Import`** takes a path with property expansions; the path is relative to the importing project ([Import element](https://learn.microsoft.com/en-us/visualstudio/msbuild/import-element-msbuild)). A missing file is an MSBuild error naming the path, which tells the modder `GameDir` is wrong.
- **`Private=false`** keeps the contract DLL out of the mod's output: the game loads its own copy ([Common MSBuild project items](https://learn.microsoft.com/en-us/visualstudio/msbuild/common-msbuild-project-items)).

### Inside the solution

`RetroComputer.Simulation` and `mods/core` reference the analyzer project with `OutputItemType="Analyzer"` and `ReferenceOutputAssembly="false"`: the analyzer's output becomes an `Analyzer` item and is not referenced as a library ([ProjectReference metadata](https://learn.microsoft.com/en-us/visualstudio/msbuild/common-msbuild-project-items#projectreference)). `mods/core` should rather import the same `RetroComputer.Mod.targets` with `GameDir` pointing at the build output, so the shipped wiring is exercised by every build of the repository.

## 5. Versions with the .NET 10 SDK

| Item | Version | Source |
|---|---|---|
| Roslyn floor for .NET 10 | **5.0.0** (Visual Studio 18.0) | [Roslyn version support](https://learn.microsoft.com/en-us/visualstudio/extensibility/roslyn-version-support); "the first version of Visual Studio that supports a new TargetFramework becomes a floor for the feature bands of that SDK for Roslyn API surface, ... analyzers" ([SDK and VS versioning](https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs)); 10.0.100 shipped with VS 18.0 |
| Compiler in SDK 10.0.300 | 5.6.0 | read on this machine |
| Compiler in SDK 10.0.404 (`global.json`) | 5.9.0 | read on this machine |
| Compiler in SDK 11.0.100 | 5.12.0 | read on this machine |
| `Microsoft.CodeAnalysis.CSharp` to compile against | **5.0.0** (published 2025-11-18); newer: 5.3.0, 5.6.0, 5.9.0, 5.12.0 | NuGet |
| `Microsoft.CodeAnalysis.Analyzers` (rules for analyzer authors, RS1035 included) | 5.9.0 or later, `PrivateAssets="all"` | NuGet |
| `Microsoft.CodeAnalysis.CSharp.Analyzer.Testing` (tests) | 1.1.4 (2026-05-22) | NuGet |
| `Microsoft.CodeAnalysis.BannedApiAnalyzers`, if used | 5.6.0, built against Roslyn 4.12.0 | NuGet, `eng/Versions.props` |
| Analyzer target framework | `netstandard2.0` | already in `Docs/architecture.md` |

An analyzer built against a newer Roslyn than the running compiler is not loaded: the compiler reports CS9057, "Analyzer assembly '{0}' cannot be used because it references version '{1}' of the compiler, which is newer than the currently running version '{2}'" ([CSharpResources.resx](https://github.com/dotnet/roslyn/blob/main/src/Compilers/CSharp/Portable/CSharpResources.resx)). Compiling against 5.0.0 keeps every .NET 10 SDK band and Visual Studio 18.0+ working. Since the analyzer only needs symbols and operations, which have been stable for years, there is no reason to go higher.

## 6. Comparison

| | BannedApiAnalyzers + our static rule | Our own analyzer (recommended) |
|---|---|---|
| Files in `modding/` | 2 Microsoft DLLs (+ satellites), `BannedSymbols.txt`, `.globalconfig`, our DLL, targets | our DLL, targets |
| Ban code to write | none | ~200 lines, same technique, MIT reference implementation to read |
| Namespace bans with exceptions | no | yes |
| Unresolved entries | silently ignored | caught by our tests |
| Severity | Warning, raised by `.globalconfig` | Error by default |
| Messages | generic "is banned in this project" + our text | our IDs, pointing at the contract's replacement |
| List editable by the modder | yes, it is a text file next to their project | no, it is inside the DLL (still convention: they can remove the `Analyzer` item) |
| Third-party notice to ship | yes (MIT) | no |
| Mutable static state | hand-written either way | hand-written |

Both options keep the same list format, so starting with BannedApiAnalyzers and moving to our own engine later only means embedding the file.

## 7. Outside the analyzer's reach

The analyzer checks symbols, so some sources of nondeterminism stay a matter of convention and of the determinism tests (same build, same seed, N cycles, same state fingerprint):

- **Enumeration order of hashed collections**: for `Dictionary<TKey,TValue>`, "the order in which the items are returned is undefined" ([Dictionary](https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.dictionary-2)). A part that iterates a dictionary to decide what to drive may differ between runtimes.
- **Reflection by string, `dynamic`, `unsafe` pointers**: partly closed by the list above, not fully.
- **A mod that removes the `Analyzer` item or adds `NoWarn`**: ADR-0006 accepts this; mods are trusted and nothing is checked at load time.

## Not verified

- The exact behaviour of each operation kind was read in the source, not run. In particular that `N:` bans child namespaces, and that declarations alone are not flagged.
- That `MicrosoftCodeAnalysisVersionForAnalyzers` was already 4.12.0 when 5.6.0 was built (read on `main` in December 2026, not at the 5.6.0 tag).
- The content of the package's `buildTransitive` props and targets, which a hand-copied DLL would not get.
- That SDK 10.0.100 carries Roslyn 5.0.0 exactly; inferred from the VS 18.0 pairing. Only 10.0.300 and 10.0.404 were read on this machine.
- The `bind` symbol reading an environment variable under `dotnet new`, and the template overall; nothing was built.

## Sources

- This repository: `Docs/architecture.md`, `Docs/adr/0006-mods-are-trusted-csharp-game-is-core-mod.md`, `global.json`.
- BannedApiAnalyzers in `dotnet/roslyn` (commit `244bb3e`): [SymbolIsBannedAnalyzerBase.cs](https://github.com/dotnet/roslyn/blob/244bb3e494d376a6e79b555a87354ef3a4ed1138/src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers/Core/SymbolIsBannedAnalyzerBase.cs), [SymbolIsBannedAnalyzer.cs](https://github.com/dotnet/roslyn/blob/244bb3e494d376a6e79b555a87354ef3a4ed1138/src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers/Core/SymbolIsBannedAnalyzer.cs), [project file](https://github.com/dotnet/roslyn/blob/244bb3e494d376a6e79b555a87354ef3a4ed1138/src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers/Core/Microsoft.CodeAnalysis.BannedApiAnalyzers.csproj), [readme](https://github.com/dotnet/roslyn/blob/244bb3e494d376a6e79b555a87354ef3a4ed1138/src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers/readme.md), [rules](https://github.com/dotnet/roslyn/blob/244bb3e494d376a6e79b555a87354ef3a4ed1138/src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers.md), [Help.md](https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers/BannedApiAnalyzers.Help.md), [eng/Versions.props](https://github.com/dotnet/roslyn/blob/244bb3e494d376a6e79b555a87354ef3a4ed1138/eng/Versions.props).
- RS1035 precedent: [SymbolIsBannedInAnalyzersAnalyzer.cs](https://github.com/dotnet/roslyn/blob/244bb3e494d376a6e79b555a87354ef3a4ed1138/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/Core/MetaAnalyzers/SymbolIsBannedInAnalyzersAnalyzer.cs), [AnalyzerBannedSymbols.txt](https://github.com/dotnet/roslyn/blob/244bb3e494d376a6e79b555a87354ef3a4ed1138/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/Core/AnalyzerBannedSymbols.txt).
- CS9057 text: [CSharpResources.resx](https://github.com/dotnet/roslyn/blob/main/src/Compilers/CSharp/Portable/CSharpResources.resx), [ErrorCode.cs](https://github.com/dotnet/roslyn/blob/main/src/Compilers/CSharp/Portable/Errors/ErrorCode.cs).
- Archived repository: [dotnet/roslyn-analyzers](https://github.com/dotnet/roslyn-analyzers).
- NuGet: [Microsoft.CodeAnalysis.BannedApiAnalyzers](https://www.nuget.org/packages/Microsoft.CodeAnalysis.BannedApiAnalyzers), [Microsoft.CodeAnalysis.CSharp](https://www.nuget.org/packages/Microsoft.CodeAnalysis.CSharp), [Microsoft.CodeAnalysis.Analyzers](https://www.nuget.org/packages/Microsoft.CodeAnalysis.Analyzers), [Microsoft.CodeAnalysis.CSharp.Analyzer.Testing](https://www.nuget.org/packages/Microsoft.CodeAnalysis.CSharp.Analyzer.Testing).
- Microsoft Learn: [Roslyn version support](https://learn.microsoft.com/en-us/visualstudio/extensibility/roslyn-version-support), [.NET SDK, MSBuild and Visual Studio versioning](https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs), [Configuration files for code analysis](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/configuration-files), [CA2211](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/quality-rules/ca2211), [Common MSBuild project items](https://learn.microsoft.com/en-us/visualstudio/msbuild/common-msbuild-project-items), [Import element](https://learn.microsoft.com/en-us/visualstudio/msbuild/import-element-msbuild), [Environment variables in a build](https://learn.microsoft.com/en-us/visualstudio/msbuild/how-to-use-environment-variables-in-a-build), [.NET templates for authors](https://learn.microsoft.com/en-us/dotnet/core/tools/custom-templates), [System.Random remarks](https://learn.microsoft.com/en-us/dotnet/fundamentals/runtime-libraries/system-random), [String.GetHashCode](https://learn.microsoft.com/en-us/dotnet/api/system.string.gethashcode), [HashCode](https://learn.microsoft.com/en-us/dotnet/api/system.hashcode), [Dictionary<TKey,TValue>](https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.dictionary-2).
- dotnet/templating wiki: [Reference for template.json](https://github.com/dotnet/templating/wiki/Reference-for-template.json), [Binding and project context evaluation](https://github.com/dotnet/templating/wiki/Binding-and-project-context-evaluation).
- SDK files on this machine: `C:\Program Files\dotnet\sdk\10.0.404\Roslyn\Microsoft.CSharp.Core.targets`, `...\Roslyn\Microsoft.Managed.Core.targets`, `...\Roslyn\bincore\Microsoft.CodeAnalysis.dll` (and the same for 10.0.300 and 11.0.100), `...\Sdks\Microsoft.NET.Sdk\analyzers`.
