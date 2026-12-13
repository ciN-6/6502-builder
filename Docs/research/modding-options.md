# Modding : options techniques

Recherche pour le ticket #19 (carte #1). La décision appartient au ticket #20 « Modding ». Ce document présente les options, les faits et les compromis, sans trancher. Sources consultées le 2026-12-12.

Note de vocabulaire : dans le glossaire, **Sandbox** désigne le build secondaire du joueur. Ici, pour l'isolation de sécurité, on écrit **« isolement »** ou **« environnement isolé »**. « Sandbox » n'apparaît que dans des noms d'API tiers (`Preset_HardSandbox`).

## Contexte rappelé

- Le contrat de modding est l'interface C# d'une Part : broches typées, `OnInputsChanged` (stabilisation combinatoire), `OnScheduledEvent` (événement planifié par la Part elle-même), et un contexte pour lire et piloter les broches et planifier des événements. Les puces du jeu passent par la même interface, sans chemin privilégié.
- La simulation tourne sur un thread .NET dédié, avec une boucle chaude sans allocation. Elle est déterministe (même Build + seed + journal d'entrées = même résultat) et vise au moins 1 MHz d'horloge 6502 en temps réel.
- Deux profils de Part :
  - **lente** : un périphérique appelé seulement quand ses entrées changent (de quelques appels à ~10⁴ appels/s) ;
  - **de bus** : RAM, ROM, VIA, décodeur. Le 6502 accède au bus à chaque cycle, donc ~10⁶ appels/s à 1 MHz.

## Réponse courte

| Option | Isolement | Déterminisme | Coût par appel (ordre de grandeur) | Distribution / plateformes | Maturité |
|---|---|---|---|---|---|
| **C# chargé à l'exécution** (`AssemblyLoadContext`) | **Aucun.** Il n'existe pas de bac à sable en .NET moderne (CAS supprimé). Le mod a les droits du jeu. | Par convention seulement (ou par une analyse d'API autorisées, coûteuse à maintenir) | ~1–5 ns : le même JIT que les puces du jeu | DLL managée, rien de natif | Stable. C'est le modèle de tModLoader et de RimWorld. |
| **Lua natif** (NLua / KeraLua, Lua 5.4) | Bon si on retire `io`/`os`/`load` binaire et qu'on limite les instructions (hook) et la mémoire (allocateur) | À construire : graine de hachage et `math.random` aléatoires par défaut | Centaines de ns (plusieurs P/Invoke + interpréteur), **estimation** | Une lib native par RID, fournie par le paquet KeraLua (win/linux/osx) | Maintenu (KeraLua 1.4.11, 2026-10) |
| **Lua C# pur** (MoonSharp, Lua 5.2) | Bon : presets `CoreModules` | Plutôt bon : ordre de `pairs` = ordre d'insertion, mais `math.random` non semé | ~µs, avec allocations (`DynValue` est une classe), **estimation** | 100 % managé, rien de natif | Peu actif jusqu'en 2026. Nouveau mainteneur, 3.0.0-beta.1 (2026-03). Dernière version stable : 2.0.0 (2016). |
| **WebAssembly** (Wasmtime .NET) | **Le plus fort** : mémoire linéaire bornée, aucun accès hôte sans import explicite | Réglable : canonicalisation NaN, *fuel* plutôt qu'*epoch*, pas de croissance mémoire | ~60 ns par appel .NET → wasm et ~20–25 ns par rappel wasm → .NET (mesures 2022 des PR du projet) | Une lib native par RID, fournie par le paquet (win/linux/osx, x64 et arm64) | Embedding .NET actif (v50.0.1, 2026-11), mais non classé dans les tiers de Wasmtime. Il reste un piège CET sous Windows. |

Ce qu'il faut retenir pour #20 :

1. **Le coût par appel ne compte que pour les Parts de bus.** À 1 MHz, tout le budget d'un cycle simulé est de ~1 µs, CPU et toutes les Parts comprises. Une Part de bus en wasm coûte de l'ordre de 10 % de ce budget. En Lua natif, de l'ordre de 20 à 50 % (estimation). En MoonSharp, elle risque de le dépasser. Pour une Part lente, toutes les options sont négligeables.
2. **Le choix est d'abord un choix de confiance.** Le C# est le plus rapide et le plus simple (c'est déjà le contrat), mais un mod C# peut tout faire sur la machine du joueur. Lua et wasm isolent, au prix d'une frontière d'appel et d'une API hôte à concevoir.
3. **Les précédents se rangent en deux familles :**
   - code non isolé et communauté de confiance : RimWorld, tModLoader ;
   - langage isolé et déterministe, conçu par le jeu : Factorio.

   Factorio sépare en plus les **données** (prototypes figés au démarrage) du **comportement** (scripts d'événements). Ce découpage correspond bien à « description d'une Part » + « comportement d'une Part ».

---

## 1. Lua en .NET

### 1.1 NLua / KeraLua (Lua natif)

**Maintenance et licence**
- NLua : MIT, dernière version **1.7.9 (2026-05-01)**, dernier commit 2026-09-13 ([NLua/NLua](https://github.com/NLua/NLua), [releases](https://github.com/NLua/NLua/releases)).
- KeraLua (le binding bas niveau sous NLua) : MIT, « C# Native bindings of Lua 5.4 », dernière version **1.4.11 (2026-10-19)**, dernier commit 2026-11-09 ([NLua/KeraLua](https://github.com/NLua/KeraLua), [nuspec 1.4.11](https://api.nuget.org/v3-flatcontainer/keralua/1.4.11/keralua.nuspec)).
- Lua 5.5 est sorti (tags `v5.5.0`, `v5.5.1` sur [lua/lua](https://github.com/lua/lua/tags)). KeraLua reste sur 5.4.

**Binaires natifs**
- Le [`KeraLua.nuspec`](https://github.com/NLua/KeraLua/blob/main/KeraLua.nuspec) embarque `lua54.dll` pour `win-x64`, `win-x86`, `win-arm64` et `win-arm`, `liblua54.so` pour `linux-x64` et `linux-arm64`, et `liblua54.dylib` sous `runtimes/osx/native` (sans RID d'architecture). La cible de build macOS compile x86_64 et arm64 ([BuildLua.OSX.targets](https://github.com/NLua/KeraLua/blob/main/build/targets/BuildLua.OSX.targets)). Que le dylib publié soit universel reste **à vérifier** avec `lipo -info`.
- Les P/Invoke sont des `[DllImport]` classiques, avec `[SuppressUnmanagedCodeSecurity]` ([NativeMethods.cs](https://github.com/NLua/KeraLua/blob/main/src/NativeMethods.cs)).
- **Pour l'export Godot** : l'export .NET fait un `dotnet publish -r <rid>` par architecture, puis embarque tout le contenu publié dans le dossier `data_*` ([ExportPlugin.cs @4.8-stable](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/editor/GodotTools/GodotTools/Export/ExportPlugin.cs), l. 249–330). Les `runtimes/<rid>/native/*` du paquet sont donc copiés automatiquement. Ce qu'il faut ajouter :
  - sur macOS, la signature et la notarisation de ce dylib en plus du reste (voir `ci-export-godot-dotnet.md`) ;
  - vérifier que l'export « universal » macOS trouve bien `runtimes/osx` pour les deux RID.

  Les mods eux-mêmes ne livrent que du texte Lua, jamais de natif.

**Coût d'un appel C# → Lua**
- Un appel passe par plusieurs P/Invoke (pousser la fonction et les arguments, `lua_pcall`, lire le résultat, dépiler), puis par l'interpréteur Lua.
- L'API haut niveau de NLua, `LuaFunction.Call(params object[] args)`, renvoie un `object[]` ([LuaFunction.cs](https://github.com/NLua/NLua/blob/main/src/LuaFunction.cs), l. 40). Elle **alloue à chaque appel** et emballe les arguments (boxing), ce qui est incompatible avec la boucle chaude sans allocation. Il faudrait appeler KeraLua directement (`PCall`, [Lua.cs](https://github.com/NLua/KeraLua/blob/main/src/Lua.cs), l. 749).
- Aucune source primaire ne publie de chiffre. **Estimation : quelques centaines de ns par appel**, à mesurer.

**Isolement**
- Ne pas ouvrir `io`, `os`, `package` ni `debug`. Charger les scripts avec `load(chunk, name, "t", env)` : le mode `"t"` refuse le bytecode, et `env` donne une table d'environnement dédiée. Le manuel prévient : « Lua does not check the consistency of the code inside binary chunks; running maliciously crafted bytecode can crash the interpreter » ([manuel 5.4, `load`](https://www.lua.org/manual/5.4/manual.html#pdf-load)).
- **Boucle infinie** : `lua_sethook` avec `LUA_MASKCOUNT` appelle un hook « after the interpreter executes every count instructions » ([manuel 5.4, `lua_sethook`](https://www.lua.org/manual/5.4/manual.html#lua_sethook)). KeraLua l'expose (`SetHook`, [Lua.cs](https://github.com/NLua/KeraLua/blob/main/src/Lua.cs), l. 1169).
- **Mémoire** : un allocateur personnalisé (`lua_setallocf`, exposé par KeraLua via `SetAllocFunction`) peut plafonner la mémoire d'un état.
- Un état Lua n'est pas thread-safe. Il faut un état par mod (ou par Part), utilisé seulement depuis le thread de simulation.

**Déterminisme : trois pièges dans Lua de base**
1. `math.random` : « Lua initializes its pseudo-random generator with the equivalent of a call to math.randomseed with no arguments, so that math.random should generate different sequences of results each time the program runs » ([manuel 5.4, §6.7](https://www.lua.org/manual/5.4/manual.html#pdf-math.random)). Il faut le remplacer par un générateur fourni par l'hôte et semé par le seed du Build.
2. L'ordre de `pairs` / `next` : « The order in which the indices are enumerated is not specified, even for numeric indices » ([manuel 5.4, `next`](https://www.lua.org/manual/5.4/manual.html#pdf-next)). De plus, la graine de hachage des chaînes est tirée **à chaque création d'état**, à partir de `time(NULL)` et d'adresses mémoire ([lstate.c v5.4.7, `luai_makeseed`](https://github.com/lua/lua/blob/v5.4.7/lstate.c#L71-L80)). L'ordre de parcours d'une table à clés chaînes peut donc changer d'une exécution à l'autre. Il y a trois parades :
   - recompiler Lua avec un `luai_makeseed` fixe (ce qui oblige à ne plus utiliser les binaires de KeraLua) ;
   - interdire `pairs` et `next` ;
   - n'exposer qu'un `pairs` trié.
3. `os.time` / `os.clock` : à retirer (en ne chargeant pas `os`).

Factorio a fait exactement ces modifications (voir §4.1).

### 1.2 MoonSharp (Lua en C# pur)

**Maintenance et licence**
- BSD 3 clauses ([LICENSE](https://github.com/moonsharp-devs/moonsharp/blob/master/LICENSE)).
- La dernière version stable sur NuGet est **2.0.0 (2016)**. Il existe une **3.0.0-beta.1 (2026-03-03)**, qui abandonne .NET < 4.5 ([release](https://github.com/moonsharp-devs/moonsharp/releases/tag/v3.0.0-beta.1)) et cible `.NETFramework4.5` et `.NETStandard2.0` ([nuspec](https://api.nuget.org/v3-flatcontainer/moonsharp/3.0.0-beta.1/moonsharp.nuspec)).
- Le site annonce en 2026-07-03 que « MoonSharp has a new maintainer/owner! » ([moonsharp.org](https://www.moonsharp.org/)). Il y a des commits jusqu'au 2026-10-14. Le projet est en reprise, pas encore stabilisé.
- Compatibilité : « 99% compatible with Lua 5.2 » (pas de tables faibles) ([README](https://github.com/moonsharp-devs/moonsharp)). Lua 5.2 n'a pas d'entiers : tous les nombres sont des `double`, ce qui suffit pour des valeurs de broches et des octets.

**Binaires natifs** : aucun. C'est son principal avantage pour l'export Godot : rien à signer ni à copier par RID.

**Coût d'un appel**
- `Script.Call(DynValue function, params DynValue[] args)` ([Script.cs](https://github.com/moonsharp-devs/moonsharp/blob/master/src/MoonSharp.Interpreter/Script.cs), l. 455). `DynValue` est une **classe** (`public sealed class DynValue`, [DynValue.cs](https://github.com/moonsharp-devs/moonsharp/blob/master/src/MoonSharp.Interpreter/DataTypes/DynValue.cs), l. 12), donc chaque valeur Lua est un objet sur le tas. Cela produit de la pression GC, et le GC .NET suspend tous les threads managés, y compris celui de la simulation.
- Le dépôt contient un banc `PerformanceComparison` contre NLua, mais aucun résultat publié ([src/DevTools/PerformanceComparison](https://github.com/moonsharp-devs/moonsharp/tree/master/src/DevTools/PerformanceComparison)). **Estimation : de l'ordre de la µs par appel**, à mesurer.

**Isolement**
- `CoreModules` est un enum de drapeaux passé au constructeur de `Script` ([sandbox.html](https://www.moonsharp.org/sandbox.html)) :
  - `Preset_HardSandbox` : chaînes, tables, maths, bit32, itérateurs ;
  - `Preset_SoftSandbox` : ajoute métatables, coroutines, `OS_Time`, `Dynamic` ;
  - aucun des deux n'inclut `LoadMethods`, `OS_System`, `IO` ni `Debug`.

  La doc prévient que `Preset_Default` « allows scripts unlimited access to the system ». Elle recommande aussi de ne jamais utiliser `InteropRegistrationPolicy.Automatic` et de passer par des objets proxy.
- Pour les boucles infinies, il y a les coroutines préemptives (`AutoYieldCounter`, [Coroutine.cs](https://github.com/moonsharp-devs/moonsharp/blob/master/src/MoonSharp.Interpreter/DataTypes/Coroutine.cs), l. 294).

**Déterminisme**
- Les tables sont des `LinkedList` indexées ([Table.cs](https://github.com/moonsharp-devs/moonsharp/blob/master/src/MoonSharp.Interpreter/DataTypes/Table.cs), l. 12–31), donc le parcours suit l'ordre d'insertion, ce qui est déterministe.
- En revanche, `math.random` est initialisé avec `new Random()` non semé ([MathModule.cs](https://github.com/moonsharp-devs/moonsharp/blob/master/src/MoonSharp.Interpreter/CoreLib/MathModule.cs), l. 35). Il faut le remplacer.
- `OS_Time` (inclus dans le preset soft) est à retirer.

---

## 2. Assemblies C# chargées à l'exécution (Godot 4 .NET)

### 2.1 `AssemblyLoadContext` et déchargement

- .NET moderne n'a qu'un seul AppDomain. Le chargement et le déchargement passent par un `AssemblyLoadContext` **collectible** (`base(isCollectible: true)`) ([How to use and debug assembly unloadability](https://learn.microsoft.com/en-us/dotnet/standard/assembly/unloadability)).
- Le déchargement est **coopératif** : « Calling the AssemblyLoadContext.Unload method just initiates the unloading ». Il ne se termine que lorsqu'aucun thread n'a de méthode du contexte sur sa pile et qu'aucune référence forte (statique, `GCHandle`, champ, local gardé par le JIT) ne pointe vers un type ou une instance du contexte (même page).
- Limites : pas de C++/CLI, et le code ReadyToRun est ignoré (même page).
- Conséquence pour le jeu : une Part de mod instanciée dans le Build, ou référencée par le planificateur d'événements, **empêche le déchargement**. Décharger un mod suppose de retirer d'abord ses Parts de la simulation. En pratique, on recharge les mods en revenant au menu, comme tModLoader (§4.3).

### 2.2 Ce que fait Godot, et les problèmes connus

- Godot charge l'assembly du projet dans son propre `PluginLoadContext`, et non dans le contexte par défaut ([PluginLoadContext.cs @4.8-stable](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/glue/GodotSharp/GodotPlugins/PluginLoadContext.cs)). Il la charge en **collectible seulement dans l'éditeur** (`LoadPlugin(assemblyPath, isCollectible: _editorHint)`, [Main.cs @4.8-stable](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/glue/GodotSharp/GodotPlugins/Main.cs), l. 151). Dans un jeu exporté, ce contexte n'est jamais déchargé.
- **Piège d'identité de type.** Le contrat (l'interface de Part, dans la bibliothèque cœur) doit être résolu par le mod depuis **le même contexte que le jeu**, par exemple via `AssemblyLoadContext.GetLoadContext(typeof(IPart).Assembly)`. Sinon il existe deux copies de l'interface et le cast échoue. Un rapport de forum décrit exactement ce symptôme, présent seulement en export avec `Assembly.LoadFrom`, et corrigé en chargeant via le contexte de l'assembly courante ([forum Godot](https://forum.godotengine.org/t/c-modloader-using-reflection-different-behaviour-when-exporting/57788)). C'est une source de faible confiance, mais elle est cohérente avec le code de `PluginLoadContext`.
- **Problèmes connus de déchargement** (dans l'éditeur, au rechargement à chaud) : [#78513](https://github.com/godotengine/godot/issues/78513) est le ticket parapluie, ouvert depuis 2023 et marqué « Any 4.x version ». Certaines bibliothèques (Newtonsoft.Json, des caches de `System.Text.Json`…) et certains usages de Godot (signaux, docks d'éditeur : [#117143](https://github.com/godotengine/godot/issues/117143), [#110784](https://github.com/godotengine/godot/issues/110784)) bloquent l'`Unload`. Godot abandonne après 1 s avec « Failed to unload assemblies. Possible causes: Strong GC handles, running threads, etc. » ([Main.cs](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/glue/GodotSharp/GodotPlugins/Main.cs), l. 234–280).
- **Scripts Godot dans un mod** : si une DLL de mod contient des classes `Node` utilisées comme scripts, il faut les enregistrer (`ScriptManagerBridge.LookupScriptsInAssembly`). Le ticket [#75352](https://github.com/godotengine/godot/issues/75352) est toujours ouvert. **Ce problème ne nous concerne pas** si une Part de mod n'implémente que l'interface du cœur pur, sans type Godot, et que le dessin procédural est décrit par des données ou par une API du jeu.
- **Fonctionne-t-il en export ?** Oui. L'export desktop utilise CoreCLR avec JIT, publié en self-contained. Le `.csproj` généré contient même `EnableDynamicLoading=true` ([ProjectGenerator.cs @4.8-stable](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/editor/GodotTools/GodotTools.ProjectEditor/ProjectGenerator.cs), l. 33). La doc Godot sur les PCK dit même, pour un projet C#, de construire la DLL du mod et de la charger avant le pack ([Exporting packs, patches, and mods](https://docs.godotengine.org/en/stable/tutorials/export/exporting_pcks.html)). **Contrainte** : l'export sait aussi produire du NativeAOT (`nativeAotPath` dans [ExportPlugin.cs](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/editor/GodotTools/GodotTools/Export/ExportPlugin.cs), l. 300). Or NativeAOT ne charge pas d'assembly à l'exécution. Des mods C# imposent donc de rester en JIT.

### 2.3 Pas de bac à sable en .NET moderne

- « Sandboxing, which relies on the runtime or the framework to constrain which resources a managed application or library uses or runs, isn't supported on .NET Framework and therefore is also not supported on .NET 6+. CAS is no longer treated as a security boundary » ([.NET Framework technologies unavailable on .NET 6+](https://learn.microsoft.com/en-us/dotnet/core/porting/net-framework-tech-unavailable)). L'alternative recommandée est une frontière du système d'exploitation : processus, conteneur, compte utilisateur.
- Les API CAS existent encore mais sont des no-op ou lèvent `PlatformNotSupportedException`. Elles sont obsolètes (`SYSLIB0003`) depuis .NET 5 ([breaking change](https://learn.microsoft.com/en-us/dotnet/core/compatibility/core-libraries/5.0/code-access-security-apis-obsolete)).
- Un mod C# a donc tous les droits du processus du jeu : fichiers, réseau, `Process.Start`, P/Invoke natif.
- **Mitigation possible, sans être une frontière** : vérifier à la compilation (Roslyn) ou au chargement (System.Reflection.Metadata) que la DLL ne référence que des API autorisées. C'est ce que fait s&box, avec un générateur de règles ([WhitelistGen](https://github.com/Facepunch/sbox-public/blob/master/engine/Tools/WhitelistGen/Program.cs)) et des règles d'accès ([AccessRules.cs](https://github.com/Facepunch/sbox-public/blob/master/engine/Sandbox.Compiling/Compiler/Access/Rules/AccessRules.cs)). Le coût de maintenance est visible : le projet garde une batterie de tests d'« évasion » (`ArrayPoolSharedEscapeTest`, `BitArrayEscapeTest`, … dans [engine/Tests/…/CodeAccess](https://github.com/Facepunch/sbox-public/tree/master/engine/Tests/Sandbox.Test.Unit/Compiling/CodeAccess)).
- Le **déterminisme** n'est pas garanti non plus. Rien n'empêche un mod d'appeler `DateTime.Now`, un `Random` non semé ou un thread. Seule une telle liste d'API autorisées, ou la confiance, le garantit.

**Coût d'un appel** : aucun surcoût de frontière. Une Part de mod est un appel d'interface JITé, comme une puce du jeu : de l'ordre de la ns. Le coût est celui du code du moddeur.

---

## 3. WebAssembly comme langage de mod (Wasmtime .NET)

**Maturité**
- [`wasmtime-dotnet`](https://github.com/bytecodealliance/wasmtime-dotnet) (Bytecode Alliance, Apache-2.0) est en **v50.0.1 (2026-11-06)** et cible `netstandard2.0`, `netstandard2.1`, `net8.0` et `net10.0` ([Wasmtime.csproj](https://github.com/bytecodealliance/wasmtime-dotnet/blob/main/src/Wasmtime.csproj)).
- Les sorties sont irrégulières (22.0.0 en 2024-07, puis 34.0.2 en 2025-08, 44.0.0, 48.0.2, 50.0.1) ([releases](https://github.com/bytecodealliance/wasmtime-dotnet/releases)).
- Les [tiers de stabilité](https://docs.wasmtime.dev/stability-tiers.html) de Wasmtime classent :
  - en tier 1 : x86_64 Windows, Linux et macOS, ainsi que les API d'embarquement Rust et C ;
  - en tier 2 : aarch64 macOS et Linux.

  L'embedding .NET (qui s'appuie sur l'API C) **n'y figure pas**.

**Binaires natifs**
- Le paquet NuGet place la lib native Wasmtime dans `runtimes/<rid>/native/` pour `linux-x64`, `linux-arm64`, `osx-x64`, `osx-arm64`, `win-x64` et `win-arm64` ([Wasmtime.csproj](https://github.com/bytecodealliance/wasmtime-dotnet/blob/main/src/Wasmtime.csproj)). Ces libs sont copiées à l'export Godot comme pour KeraLua (§1.1). Elles sont plus lourdes : un compilateur Cranelift complet est embarqué.
- Les mods livrent des `.wasm`, portables entre plateformes.

**Isolement** (le plus fort des options)
- La mémoire linéaire est vérifiée : chaque accès hors bornes est piégé. Par défaut, elle est précédée d'une zone de garde de 2 Go. Le module n'a accès à rien hors de ses imports. WASI suit un modèle par capacités ([Security](https://docs.wasmtime.dev/security.html)). Pour un mod de Part, on ne fournit **pas** WASI : seulement les imports de l'API de Part.
- Les limites de ressources passent par `Store.SetLimits` (mémoire, tables, instances) et l'interruption par `Config.WithFuelConsumption` / `Store.Fuel` ([Config.cs](https://github.com/bytecodealliance/wasmtime-dotnet/blob/main/src/Config.cs), [Store.cs](https://github.com/bytecodealliance/wasmtime-dotnet/blob/main/src/Store.cs)).
- **Piège Windows** : sous .NET 9+, l'apphost active les *shadow stacks* matérielles (Intel CET). Une trappe wasm signalée par exception (division par zéro, `unreachable`, accès hors bornes) termine alors le processus (0xC0000409) au lieu de lever `TrapException`. Le ticket [#374](https://github.com/bytecodealliance/wasmtime-dotnet/issues/374) est ouvert. Le contournement est `Config.WithSignalsBasedTraps(false)`, ajouté en 2026-10 ([PR #390](https://github.com/bytecodealliance/wasmtime-dotnet/pull/390)), au prix d'un peu de vitesse. Godot lance son propre exécutable, pas l'apphost .NET : **à vérifier** si `godot.exe` active CET.

**Déterminisme** ([Deterministic Wasm execution](https://docs.wasmtime.dev/examples-deterministic-wasm-execution.html))
- Pas d'import hôte non déterministe.
- `WithCraneliftNaNCanonicalization(true)`, et `WithRelaxedSIMD(..., deterministic: true)` ou relaxed SIMD désactivé.
- Interrompre au **fuel**, pas à l'epoch, qui est non déterministe. Si la consommation de fuel doit être identique entre machines, désactiver `memory_init_cow` (`WithMemoryInitCopyOnWrite(false)`).
- `memory.grow` peut réussir ou échouer de façon non déterministe : fixer max = min, ou rejeter `grow`.

**Coût d'un appel** (mesures publiées dans les PR du projet, .NET 6, Windows 10 x64, 2022)
- .NET → wasm, fonction `(param i32)` via `GetAction<int>` : 2 000 000 appels en ~0,124 s, soit **~60 ns/appel** ([PR #194](https://github.com/bytecodealliance/wasmtime-dotnet/pull/194)).
- wasm → .NET (rappel hôte `Action<int>`) : 2 000 000 rappels en ~0,043–0,049 s, soit **~20–25 ns/rappel**. Ces rappels sont sans allocation quand ils n'utilisent ni `Caller` ni `Function` ([PR #186](https://github.com/bytecodealliance/wasmtime-dotnet/pull/186)).
- Une Part de bus qui fait 1 entrée + ~3 lectures/écritures de broches coûte donc ~130 ns par cycle. On peut réduire ce coût en échangeant l'état des broches par la mémoire linéaire plutôt que par des rappels.

**Langage du moddeur**
- Rust, C/C++, Zig ou AssemblyScript compilent bien vers wasm.
- Le **C# vers wasm** passe par [componentize-dotnet](https://github.com/bytecodealliance/componentize-dotnet), qui dépend de NativeAOT-LLVM depuis un flux NuGet `dotnet-experimental`. C'est encore expérimental.
- Les moddeurs ne pourraient donc pas réutiliser simplement le contrat C# des puces du jeu.

---

## 4. Précédents

### 4.1 Factorio : données puis contrôle, Lua isolé et déterministe

- **Étapes** ([Data Lifecycle](https://lua-api.factorio.com/latest/auxiliary/data-lifecycle.html)) :
  - *settings* ;
  - *data* : les mods remplissent la table `data` de prototypes, en trois passes (`data`, `data-updates`, `data-final-fixes`) ;
  - *control* : scripts d'événements pendant la partie.

  Après l'étape data, « prototypes can no longer be modified ». La partie runtime ne peut que réagir à des événements.
- **Déterminisme** : tout écart désynchronise le multijoueur et les replays. En `on_load`, faire autre chose que les trois usages permis « will lead to desyncs, breaking both multiplayer and replays » (même page).
- **Lua modifié** ([Libraries and functions](https://lua-api.factorio.com/latest/auxiliary/libraries.html)), base Lua 5.2.1 :
  - `io`, `os`, `coroutine`, `loadfile` et `dofile` sont inaccessibles ;
  - `load` refuse le bytecode ;
  - `pairs` suit l'ordre d'insertion (clés 1–1024 d'abord) ;
  - `math.random` est semé par la carte ;
  - `math.randomseed` ne fait rien ;
  - les fonctions trigonométriques et exponentielles sont réimplémentées.
- **Sécurité** : aucun code natif possible, donc pas d'enjeu de malware dans le code des mods.
- **Distribution** : portail officiel (mods.factorio.com) et navigateur en jeu, pas de Steam Workshop. Le mod est un zip `{name}_{version}`.
- **Compatibilité** : `info.json` déclare `factorio_version` (une seule version majeure) et des `dependencies` avec opérateurs (`!`, `?`, `(?)`, `~`, `>=` …) ([Mod structure](https://lua-api.factorio.com/latest/auxiliary/mod-structure.html)). L'ordre de chargement est déterministe : profondeur de dépendance, puis nom.

### 4.2 RimWorld : défs XML + DLL C#, Harmony

- **Dossiers** ([Mod folder structure](https://rimworldwiki.com/wiki/Modding_Tutorials/Mod_folder_structure), wiki communautaire) :
  - `About/About.xml` ;
  - `Defs/` : les défs XML, « the primary content definition and configuration source » ;
  - `Patches/` : des PatchOperations XML sur les défs des autres ;
  - `Assemblies/` : DLL « automatically loaded by RimWorld » ;
  - des dossiers par version (`1.4/`, `Common/`) ou `LoadFolders.xml`.
- **Code** : DLL .NET en pleine confiance. Pour modifier le code du jeu, qui n'expose pas d'API de comportement, les moddeurs utilisent [Harmony](https://harmony.pardeike.net/articles/intro.html), « a library for patching, replacing and decorating .NET methods during runtime » (préfixe, postfixe, IL). **Pertinence pour nous : faible.** Notre contrat est une interface explicite, donc pas besoin de patcher le jeu.
- **Sécurité** : aucune isolation, la confiance repose sur le Workshop et la communauté.
- **Compatibilité** : `supportedVersions` dans About.xml. Une version non listée donne un **avertissement**, pas un blocage. Il y a aussi `modDependencies`, `loadBefore` / `loadAfter` (avertissements) et `forceLoadBefore` / `forceLoadAfter` ([About.xml](https://rimworldwiki.com/wiki/Modding_Tutorials/About.xml)).
- **Distribution** : Steam Workshop. Les dépendances doivent être redéclarées dans Steam (« Steam Workshop does not use this field automatically »).

### 4.3 tModLoader : DLL C# dans un `.tmod`, un ALC collectible par mod

- **Chargement** : chaque mod a son `ModLoadContext : AssemblyLoadContext`, créé collectible (`base(mod.Name, true)`). Au déchargement, tModLoader garde des `WeakReference` et prévient si un contexte « still using memory » ([AssemblyManager.cs](https://github.com/tModLoader/tModLoader/blob/1.4.5/patches/tModLoader/Terraria/ModLoader/Core/AssemblyManager.cs), l. 24–60 et 175–305). Le wiki consacre un guide entier à « Fixing Mod Not Fully Unloaded » : statiques à remettre à `null`, références à des classes du jeu ([wiki](https://github.com/tModLoader/tModLoader/wiki/Fixing-Mod-Not-Fully-Unloaded)). C'est le coût pratique du déchargement coopératif (§2.1).
- **Sécurité** : du code C# en pleine confiance. Les règles du Workshop interdisent les contenus malveillants, et des retraits sont possibles ([Workshop](https://github.com/tModLoader/tModLoader/wiki/Workshop)).
- **Distribution** : Steam Workshop (app tModLoader dédiée) depuis 1.4. Il fallait auparavant un navigateur de mods maison.
- **Compatibilité** :
  - Un mod peut publier en même temps une build pour *stable* et une pour *preview*. « tModLoader will enable the appropriate version of the mod depending on the version of tModLoader the user is running » ([Workshop](https://github.com/tModLoader/tModLoader/wiki/Workshop)).
  - Les ruptures d'API sont accompagnées de **tModPorter**, qui réécrit automatiquement le code source des mods ([Contributing to tModPorter](https://github.com/tModLoader/tModLoader/wiki/Contributing-to-tModPorter)).
  - Le cycle de sortie est mensuel, de preview vers stable ([Release Cycle](https://github.com/tModLoader/tModLoader/wiki/tModLoader-Release-Cycle)).

### 4.4 Godot : packs PCK

- `ProjectSettings.LoadResourcePack()` monte un `.pck` (scènes, ressources, GDScript) par-dessus `res://`. Par défaut, un fichier du même chemin remplace l'original. Pour du C#, il faut charger la DLL à part, avant le pack ([Exporting packs, patches, and mods](https://docs.godotengine.org/en/stable/tutorials/export/exporting_pcks.html)).
- La doc classe le chargement de PCK comme une faille dans trois scénarios, dont « a user downloads a mod with malicious code ». Pour les correctifs, elle suggère de signer les PCK par clé asymétrique.
- **Pertinence** : le PCK est un format de **ressources** de vue. Il ne sert pas au comportement d'une Part, qui vit dans le cœur pur sans Godot. Il pourrait servir à des assets de mod, mais le jeu dessine tout par code.

### 4.5 Canaux de distribution

- **Steam Workshop** : en mode « Ready-to-use », « players can download content without any curation ». La page laisse au développeur de rendre « harder for bad actors to ship malicious or unsafe content » ([Steam Workshop](https://partner.steamgames.com/doc/features/workshop)). Valve ne promet aucune analyse. Côté Godot, il existe [GodotSteam](https://github.com/GodotSteam/GodotSteam) et des bindings C#. Le Workshop suppose que le jeu soit sur Steam.
- **mod.io** : intergiciel UGC multiplateforme ([docs](https://docs.mod.io/)). Chaque envoi passe par « Automated Scanning moderation », y compris l'« Virus and malware scanning », plus une modération par règles et par signalements ([Moderation](https://docs.mod.io/moderation)). Il fournit des SDK Unity, Unreal, C++ et REST. **Pas de plugin Godot officiel** trouvé : il faudrait passer par REST.
- **Sans plateforme** : un dossier `mods/` local et des fichiers partagés à la main (itch.io, GitHub).

---

## 5. Coût par appel : synthèse chiffrée

Le budget est de **~1 µs par cycle simulé** à 1 MHz en temps réel, pour toute la simulation : CPU, stabilisation des Nets et toutes les Parts.

| Option | Surcoût par appel | Part de bus (10⁶ appels/s) | Part lente (≤10⁴ appels/s) | Source |
|---|---|---|---|---|
| C# (ALC) | ~1–5 ns (appel d'interface JITé) | ~0,1–0,5 % du budget | négligeable | mécanisme : même JIT que les puces du jeu. **Ordre de grandeur, non mesuré ici.** |
| Wasmtime .NET | ~60 ns par entrée + ~20–25 ns par rappel hôte | ~10–15 % du budget par Part (1 entrée + ~3 rappels) | négligeable (~0,1 % d'un cœur) | PR #194 / #186 (mesures 2022, .NET 6) |
| NLua / KeraLua | plusieurs P/Invoke + interprète : **~100–500 ns** | ~10–50 % du budget par Part. Avec l'API haut niveau de NLua : allocations à chaque appel. | négligeable | **estimation** (aucune source primaire chiffrée) |
| MoonSharp | interprète managé avec `DynValue` alloués : **~1 µs ou plus** | ≥ 100 % du budget : incompatible avec le temps réel à 1 MHz pour une Part de bus | acceptable (~1 % d'un cœur) | **estimation** (aucune source primaire chiffrée) |

À mesurer dans un spike avant #20 : un banc BenchmarkDotNet avec la même Part (par exemple une RAM 32 Ko sur le bus) dans les quatre variantes. Il doit mesurer le temps par appel et les allocations par appel (`MemoryDiagnoser`).

## 6. Compromis à trancher dans #20

- **Confiance vs vitesse.** Le C# est gratuit en performance et réutilise le contrat tel quel, mais il n'offre aucun isolement. L'isolement coûte une frontière d'appel et une API hôte à concevoir et versionner. Wasm donne le meilleur isolement pour un coût modéré, mais limite le choix de langage du moddeur. Lua est le plus accessible, mais lent pour le bus.
- **Profil des Parts.** On peut séparer les cas :
  - les Parts de bus restent en C# du jeu, ou sont décrites de façon **déclarative** (RAM, ROM, registres mappés, décrits comme données et exécutés par du code du jeu) ;
  - le code de mod est réservé aux Parts lentes.

  C'est la séparation données / contrôle de Factorio, appliquée à la fréquence d'appel.
- **Déterminisme.**
  - Lua et wasm : il s'obtient par construction (environnement filtré, générateur fourni par l'hôte, fuel).
  - C# : il faut la confiance ou une liste d'API autorisées (précédent s&box, coûteux).
- **Déchargement.**
  - Lua et wasm : jeter l'état ou le `Store` suffit.
  - C# : il faut un ALC collectible par mod, retirer les Parts avant `Unload`, et accepter des échecs de déchargement (cf. tModLoader). Le plus simple est de recharger au menu.
- **Natif à livrer.** MoonSharp et C# n'ajoutent rien. KeraLua et Wasmtime ajoutent une lib native par RID, à signer et notariser sur macOS.
- **Compatibilité de versions.**
  - C# : un contrat dans une assembly séparée et stable. Ajouter un membre ne casse pas les mods. Retirer ou changer une signature lève `MissingMethodException` au JIT.
  - Lua et wasm : la version est portée par la table ou les imports exposés. Un import wasm absent fait échouer l'instanciation, de façon explicite.
  - Il faut dans tous les cas déclarer une version de contrat dans le manifeste du mod (`factorio_version`, `supportedVersions`, builds stable/preview de tModLoader).

## Points à vérifier (spike)

1. Le banc de coût par appel du §5 sur la machine cible, allocations comprises.
2. L'export Godot 4.8 avec KeraLua et avec Wasmtime : présence des libs natives dans `data_*` pour chaque RID, et export macOS universel.
3. Le chargement d'une DLL de mod en export, avec le contrat résolu depuis le contexte du jeu (pas de double type).
4. Si `godot.exe` active CET sous Windows (piège des trappes Wasmtime).
5. Pour Lua natif : un build de `lua54` avec `luai_makeseed` fixe, ou un `pairs` trié exposé par l'hôte.

## Sources

- Lua : [manuel 5.4](https://www.lua.org/manual/5.4/manual.html), [lua/lua lstate.c v5.4.7](https://github.com/lua/lua/blob/v5.4.7/lstate.c), [NLua](https://github.com/NLua/NLua), [KeraLua](https://github.com/NLua/KeraLua) (+ [nuspec](https://github.com/NLua/KeraLua/blob/main/KeraLua.nuspec)), [MoonSharp](https://github.com/moonsharp-devs/moonsharp), [moonsharp.org](https://www.moonsharp.org/), [MoonSharp sandbox](https://www.moonsharp.org/sandbox.html)
- .NET : [Assembly unloadability](https://learn.microsoft.com/en-us/dotnet/standard/assembly/unloadability), [Technologies unavailable on .NET 6+](https://learn.microsoft.com/en-us/dotnet/core/porting/net-framework-tech-unavailable), [CAS APIs obsolete](https://learn.microsoft.com/en-us/dotnet/core/compatibility/core-libraries/5.0/code-access-security-apis-obsolete)
- Godot 4.8-stable : [PluginLoadContext.cs](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/glue/GodotSharp/GodotPlugins/PluginLoadContext.cs), [Main.cs](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/glue/GodotSharp/GodotPlugins/Main.cs), [ExportPlugin.cs](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/editor/GodotTools/GodotTools/Export/ExportPlugin.cs), [ProjectGenerator.cs](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/editor/GodotTools/GodotTools.ProjectEditor/ProjectGenerator.cs), tickets [#78513](https://github.com/godotengine/godot/issues/78513), [#75352](https://github.com/godotengine/godot/issues/75352), [Exporting packs, patches, and mods](https://docs.godotengine.org/en/stable/tutorials/export/exporting_pcks.html)
- Wasmtime : [wasmtime-dotnet](https://github.com/bytecodealliance/wasmtime-dotnet) (+ PR [#163](https://github.com/bytecodealliance/wasmtime-dotnet/pull/163), [#186](https://github.com/bytecodealliance/wasmtime-dotnet/pull/186), [#194](https://github.com/bytecodealliance/wasmtime-dotnet/pull/194), [#390](https://github.com/bytecodealliance/wasmtime-dotnet/pull/390), ticket [#374](https://github.com/bytecodealliance/wasmtime-dotnet/issues/374)), [Security](https://docs.wasmtime.dev/security.html), [Deterministic execution](https://docs.wasmtime.dev/examples-deterministic-wasm-execution.html), [Stability tiers](https://docs.wasmtime.dev/stability-tiers.html), [componentize-dotnet](https://github.com/bytecodealliance/componentize-dotnet)
- Précédents : [Factorio Data Lifecycle](https://lua-api.factorio.com/latest/auxiliary/data-lifecycle.html), [Factorio libraries](https://lua-api.factorio.com/latest/auxiliary/libraries.html), [Factorio mod structure](https://lua-api.factorio.com/latest/auxiliary/mod-structure.html) ; RimWorld [About.xml](https://rimworldwiki.com/wiki/Modding_Tutorials/About.xml) et [folder structure](https://rimworldwiki.com/wiki/Modding_Tutorials/Mod_folder_structure) (wiki communautaire, Ludeon ne publie pas de doc de modding) ; [Harmony](https://harmony.pardeike.net/articles/intro.html) ; tModLoader [AssemblyManager.cs](https://github.com/tModLoader/tModLoader/blob/1.4.5/patches/tModLoader/Terraria/ModLoader/Core/AssemblyManager.cs), wiki [Workshop](https://github.com/tModLoader/tModLoader/wiki/Workshop), [Fixing Mod Not Fully Unloaded](https://github.com/tModLoader/tModLoader/wiki/Fixing-Mod-Not-Fully-Unloaded), [tModPorter](https://github.com/tModLoader/tModLoader/wiki/Contributing-to-tModPorter), [Release Cycle](https://github.com/tModLoader/tModLoader/wiki/tModLoader-Release-Cycle) ; s&box [WhitelistGen](https://github.com/Facepunch/sbox-public/blob/master/engine/Tools/WhitelistGen/Program.cs), [AccessRules.cs](https://github.com/Facepunch/sbox-public/blob/master/engine/Sandbox.Compiling/Compiler/Access/Rules/AccessRules.cs)
- Distribution : [Steam Workshop](https://partner.steamgames.com/doc/features/workshop), [mod.io](https://docs.mod.io/), [mod.io Moderation](https://docs.mod.io/moderation), [GodotSteam](https://github.com/GodotSteam/GodotSteam)
