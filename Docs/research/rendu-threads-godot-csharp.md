# Rendu procédural, threads et i18n dans Godot 4 .NET

Recherche pour le ticket #5 (carte #1). Version visée : **Godot 4.8-stable** (sortie le 2026-12-10), dont les projets C# générés ciblent **`net10.0`** ([ProjectGenerator.cs @4.8-stable](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/editor/GodotTools/GodotTools.ProjectEditor/ProjectGenerator.cs)). Les pages de doc citées sont celles de `docs.godotengine.org/en/stable` (en-tête « Godot Engine 4.8 documentation »).

## Réponse courte

- **Dessin** : un nœud `Node2D` par pièce, qui dessine dans `_Draw()`. Les commandes sont mises en cache par le moteur et ne sont rejouées que sur `QueueRedraw()`. Séparer en couches selon la fréquence de changement : plaque et trous (statique), pièces et fils (change à l'édition), état électrique (LED, niveaux : change à la simulation), oscilloscope (chaque frame). Le zoom et le pan passent par `Camera2D` : pas de redessin. `Line2D`, `MultiMesh` et `RenderingServer` sont des outils de dernier recours à cette échelle (centaines de pièces).
- **Threads** : un `System.Threading.Thread` .NET dédié, qui possède la simulation et ne touche jamais l'arbre de scène. Échanges : commandes UI → sim par `ConcurrentQueue<T>`, état sim → UI par snapshot publié avec `Interlocked.Exchange` (triple buffer), événements rares par une seconde `ConcurrentQueue<T>`. Le thread principal **interroge** (poll) dans `_Process`. Pas de `CallDeferred` par cycle. Boucle de simulation sans allocation, car le GC .NET suspend tous les threads managés.
- **i18n** : CSV à clés (`?context` et `?plural` depuis 4.6) ou PO, `Tr()` / `TrN()` / `TranslationServer.SetLocale()` depuis C#. La bibliothèque pure n'émet que des **clés de message + arguments nommés** (structs), jamais de texte. La couche Godot traduit. Attention : le générateur de POT de Godot ne scanne pas le C#.

---

## 1. Dessin procédural

### 1.1 Ce que fait `_Draw()` et pourquoi c'est la bonne base

- `_Draw()` est appelé une fois, et les commandes émises sont **mémorisées** : « the draw commands are cached and remembered, so further calls are unnecessary ». Le moteur ne rappelle `_Draw()` que si on appelle `QueueRedraw()` ([Custom drawing in 2D](https://docs.godotengine.org/en/stable/tutorials/2d/custom_drawing_in_2d.html)). La classe le confirme : les canvas items « don't need to be redrawn on every frame, improving the performance significantly » ([CanvasItem](https://docs.godotengine.org/en/stable/classes/class_canvasitem.html)).
- Les appels `Draw*` ne sont valides que dans `_Draw()`, dans `_Notification(NotificationDraw)` ou dans un handler du signal `draw` ([CanvasItem](https://docs.godotengine.org/en/stable/classes/class_canvasitem.html)).
- Le dessin custom est fait pour beaucoup d'objets simples, comme une grille ou un plateau : « Custom drawing avoids the overhead of using a large number of nodes » ([Custom drawing in 2D](https://docs.godotengine.org/en/stable/tutorials/2d/custom_drawing_in_2d.html)).
- Primitives utiles (toutes sur `CanvasItem`) : `DrawRect`, `DrawCircle(filled, antialiased)`, `DrawLine`, `DrawPolyline`, `DrawPolylineColors` (dégradé par segment), `DrawMultiline` (« faster than using individual `draw_line()` calls »), `DrawMultilineColors`, `DrawDashedLine` (fils « en cours de pose »), `DrawString` (avec `ThemeDB.FallbackFont` ou une police chargée), `DrawSetTransform` (dessiner une puce tournée sans nœud supplémentaire) ([CanvasItem](https://docs.godotengine.org/en/stable/classes/class_canvasitem.html)).
- **Épaisseur** : une `width` négative dessine des primitives fines qui **restent fines au zoom**. Une `width` positive suit l'échelle. L'antialiasing de `DrawArc` et `DrawPolyline` n'existe qu'avec une `width` positive ([CanvasItem](https://docs.godotengine.org/en/stable/classes/class_canvasitem.html)). Pour le jeu : contours fins des trous et grille en `-1`, fils et pattes en largeur positive.

### 1.2 Batching (ce qui coûte réellement)

- Le renderer Vulkan/RD (`RendererCanvasRenderRD`) batche les items 2D depuis **Godot 4.4** ([PR #92797](https://github.com/godotengine/godot/pull/92797), mergée le 2024-09-11, milestone 4.4). Les retours dans la PR indiquent que `draw_rect`, `draw_texture` et `draw_line` sont batchés, alors que `draw_arc`, `draw_circle` et `draw_polygon` font encore un draw call chacun (test sur 4.4 dev6, non vérifié sur 4.8).
- Le principe : « Multiple similar items are grouped together and rendered in a batch, via a single draw call » ; les changements de matériau ou de texture cassent les lots ([GPU optimization](https://docs.godotengine.org/en/stable/tutorials/performance/gpu_optimization.html)).
- `Line2D` « is not accelerated by batching when being anti-aliased » ([Line2D](https://docs.godotengine.org/en/stable/classes/class_line2d.html)).

Conséquence pratique : préférer `DrawRect` (trous carrés de breadboard, pixels LCD, corps de puces) et `DrawMultiline` (beaucoup de segments en un appel) aux cercles et polygones répétés des centaines de fois. Si des trous ronds sont voulus, voir le shader en 1.4. **À mesurer** avec le moniteur « draw calls » sur la vraie scène : les chiffres de la PR ne sont pas une garantie pour 4.8.

### 1.3 Stratégie de couches : quoi redessiner, quand

| Couche | Contenu | Technique | Redessin |
|---|---|---|---|
| 0. Plaque | fond, rails, centaines de trous, repères | un seul `Node2D` avec `_Draw()` (ou un `ColorRect` + shader, voir 1.4) | jamais après le premier dessin, sauf changement de taille de plaque |
| 1. Pièces | un `Node2D` par puce, résistance, LED, afficheur, fil | `_Draw()` local à la pièce, coordonnées locales | seulement la pièce éditée (pose, déplacement, suppression) |
| 2. État électrique | LED allumée, couleur d'un fil selon niveau logique, sondes | changer `SelfModulate`/`Modulate` d'un nœud dessiné en blanc, ou un petit nœud enfant redessiné | seulement si la valeur du snapshot a **changé** depuis la frame précédente |
| 3. LCD | 16×2 caractères en matrices 5×8 | un nœud, `DrawRect` par pixel allumé | quand le contenu DDRAM/CGRAM du snapshot change |
| 4. Oscilloscope | courbes | `DrawPolyline` avec un `Vector2[]` réutilisé, sous-échantillonné à la largeur en pixels | chaque frame quand visible |
| 5. Survol / sélection | trou survolé, fil fantôme pendant la pose | nœud overlay séparé | quand le trou survolé change (pas à chaque mouvement de souris) |
| 6. UI | panneaux, objectifs, textes | nœuds `Control` | gérés par Godot |

Règles qui découlent des sources :

- **Ne jamais redessiner une grosse couche pour un petit changement.** Le cache est par `CanvasItem`. Découper en nœuds permet de n'invalider que ce qui change.
- **Zoom et pan = transformation, pas redessin.** Les commandes sont enregistrées en coordonnées locales. Un `Camera2D` ou un changement de `Transform` les réapplique. Les lignes en `width < 0` restent fines au zoom ([CanvasItem](https://docs.godotengine.org/en/stable/classes/class_canvasitem.html)).
- **Comparer avant d'invalider.** La doc montre déjà ce schéma : ne pas redessiner si la position de la souris n'a pas changé ([Custom drawing in 2D](https://docs.godotengine.org/en/stable/tutorials/2d/custom_drawing_in_2d.html)). Appliquer la même règle à chaque valeur du snapshot.
- **Redessiner chaque frame uniquement ce qui change chaque frame** (l'oscilloscope). La doc le dit pour `_Process` + `QueueRedraw()` : seulement si la sortie change à chaque frame ([Custom drawing in 2D](https://docs.godotengine.org/en/stable/tutorials/2d/custom_drawing_in_2d.html)).
- Avec des centaines de pièces, « un nœud par pièce » reste dans le domaine où les nœuds sont adaptés. La doc des serveurs réserve l'API bas niveau aux cas de « tens of thousands of instances » traités chaque frame ([Optimization using Servers](https://docs.godotengine.org/en/stable/tutorials/performance/using_servers.html)).

### 1.4 Options alternatives, et quand les prendre

- **Shader `canvas_item` sur un `ColorRect`** pour la grille de trous : un seul quad, la grille est calculée par pixel à partir de `UV` (ou `FRAGCOORD`) et d'uniforms (pas, rayon, nombre de colonnes). Coût de redessin nul, rendu net à tout zoom, trous ronds sans `DrawCircle` répétés ([CanvasItem shaders](https://docs.godotengine.org/en/stable/tutorials/shaders/shader_reference/canvas_item_shader.html)). C'est la meilleure option si la couche 0 doit rester parfaite au zoom fort. Sinon `_Draw()` suffit.
- **Cache en texture via `SubViewport`** : `render_target_update_mode = UPDATE_ONCE` (« Update the render target once, then switch to UPDATE_DISABLED ») fige une couche complexe en texture ([SubViewport](https://docs.godotengine.org/en/stable/classes/class_subviewport.html)). Inutile tant que `_Draw()` suffit, puisque `_Draw()` est déjà mis en cache. Utile seulement si une couche devient très lourde en commandes et ne change jamais. Inconvénient : rendu pixelisé au zoom.
- **`Line2D`** : un nœud par polyligne, avec joints (sharp, bevel, round), caps, dégradé et texture ([Line2D](https://docs.godotengine.org/en/stable/classes/class_line2d.html)). Pratique pour un fil édité à la souris (ajout de points), mais l'antialiasing casse le batching. Pour des centaines de fils statiques, `DrawPolyline` dans le `_Draw()` du fil suffit.
- **`MultiMeshInstance2D`** : un seul draw call pour beaucoup d'instances identiques ([MultiMeshInstance2D](https://docs.godotengine.org/en/stable/classes/class_multimeshinstance2d.html)). La doc le situe pour des « hundreds of thousands or millions » d'instances, et le culling est tout ou rien pour le MultiMesh entier ([Optimization using MultiMeshes](https://docs.godotengine.org/en/stable/tutorials/performance/using_multimesh.html)). Surdimensionné ici.
- **`RenderingServer.CanvasItem*` directement** : RID créés à la main, primitives non modifiables (il faut `CanvasItemClear` puis tout réajouter), et les fonctions qui renvoient une valeur peuvent bloquer le rendu ([Optimization using Servers](https://docs.godotengine.org/en/stable/tutorials/performance/using_servers.html)). Pas justifié à cette échelle.

### 1.5 Pièges C# propres au dessin

- Les tableaux passés à `DrawPolyline(Vector2[] …)` et similaires sont des « packed arrays » côté moteur. Toute traversée vers le moteur passe par du marshaling, ce qui copie les éléments ([C# collections](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_collections.html)). Allouer le `Vector2[]` de l'oscilloscope une fois et le réutiliser. Faire un seul appel avec beaucoup de points plutôt que beaucoup d'appels.
- Les types `Godot.Collections.*` ne servent qu'à parler au moteur. Pour les données internes, les collections .NET sont plus rapides ([C# collections](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_collections.html)).
- `string` → `StringName` est une conversion implicite qui **alloue** (`new StringName(from)`, [StringName.cs @4.8-stable](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/glue/GodotSharp/GodotSharp/Core/StringName.cs)). Mettre en cache les `StringName` utilisés à chaque frame (noms de paramètres de shader, clés `Tr` répétées).

---

## 2. Simulation sur un autre thread

### 2.1 Les règles de Godot

Source principale : [Thread-safe APIs](https://docs.godotengine.org/en/stable/tutorials/performance/thread_safe_apis.html).

- « Interacting with the active scene tree is not thread-safe. » Depuis un autre thread, on passe par `call_deferred` / `set_deferred`.
- Construire un sous-arbre **hors** de l'arbre actif depuis un thread est permis. On l'ajoute ensuite depuis le thread principal.
- Les nœuds qui dessinent (2D/3D) ne sont pas thread-safe. Il faut éviter les appels qui touchent le GPU (création de textures, modification d'images) depuis d'autres threads.
- La plupart des singletons globaux sont thread-safe. Modifier une même ressource depuis plusieurs threads ne l'est pas.
- `call_deferred` exécute l'appel « during idle time », c'est-à-dire principalement en fin de frame de process et de physique ([Object](https://docs.godotengine.org/en/stable/classes/class_object.html)). En C# : `Callable.From(() => …).CallDeferred()` ou `node.CallDeferred(Node.MethodName.X, …)` ([Callable.cs @4.8-stable](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/glue/GodotSharp/GodotSharp/Core/Callable.cs)).
- `Node.CallThreadSafe()` exécute l'appel tout de suite si c'est permis, sinon il le diffère. Les *thread groups* (`ProcessThreadGroup`) servent à faire tourner des `_Process` de nœuds hors du thread principal ([Node](https://docs.godotengine.org/en/stable/classes/class_node.html)). Ce n'est pas notre besoin : notre simulation n'est pas un nœud.

### 2.2 `WorkerThreadPool` ou thread .NET ?

- `WorkerThreadPool` crée ses threads au démarrage et sert à découper du travail en tâches, ou en tâches de groupe pour paralléliser une boucle. **Chaque tâche doit être attendue** (`WaitForTaskCompletion`), et la doc prévient que c'est contre-productif si la tâche n'est pas coûteuse ([WorkerThreadPool](https://docs.godotengine.org/en/stable/classes/class_workerthreadpool.html)). Une boucle de simulation infinie occuperait un worker du pool en permanence.
- La doc Godot elle-même : « If using other languages (C#, C++), it may be easier to use the threading classes they support » ([Using multiple threads](https://docs.godotengine.org/en/stable/tutorials/performance/using_multiple_threads.html)).
- Côté .NET, `TaskCreationOptions.LongRunning` indique au scheduler qu'un thread supplémentaire peut être nécessaire ([TaskCreationOptions](https://learn.microsoft.com/en-us/dotnet/api/system.threading.tasks.taskcreationoptions)). C'est équivalent en pratique, mais moins explicite qu'un thread nommé.

**Recommandation** : un `new Thread(Run) { IsBackground = true, Name = "Sim6502" }` dédié, démarré au chargement de la scène (créer un thread est lent, surtout sous Windows : [Using multiple threads](https://docs.godotengine.org/en/stable/tutorials/performance/using_multiple_threads.html)). Arrêt : drapeau d'annulation (`CancellationToken` ou `volatile bool`), puis `Join()` dans `_ExitTree()`. C'est l'équivalent du `wait_to_finish()` que la doc impose pour les `Thread` Godot. `WorkerThreadPool` reste utile pour des calculs ponctuels (par exemple une analyse de circuit lourde lancée une fois).

### 2.3 Cadencer 1 MHz

Une simulation à ~1 M cycles/s ne doit **pas** faire un aller-retour par cycle avec le thread principal. Schéma :

1. Le thread sim lit une horloge (`Stopwatch`), calcule combien de cycles sont dus depuis le dernier tour (cible × temps écoulé), et les exécute **par tranches** (par exemple ~1 ms = ~1000 cycles).
2. Entre deux tranches : vider la file de commandes, publier un snapshot si ~16 ms se sont écoulées, puis céder le CPU (`Thread.Sleep(0)` / `Thread.Yield()` / `SpinWait` selon la précision voulue).
3. En mode pas-à-pas ou horloge manuelle (stages 1 à 3 du projet), le thread attend une commande (`SemaphoreSlim` ou `ManualResetEventSlim`) au lieu de tourner à vide. C'est le schéma sémaphore de la doc Godot ([Using multiple threads](https://docs.godotengine.org/en/stable/tutorials/performance/using_multiple_threads.html)).

### 2.4 Échanges de données thread-safe

Principe : **un seul propriétaire par donnée**. Le thread sim possède l'état de la machine. Le thread principal possède les nœuds. Seuls des messages et des copies traversent.

| Sens | Contenu | Structure | Pourquoi |
|---|---|---|---|
| UI → sim | « appuyer sur RESET », « basculer l'interrupteur », « pas d'horloge », « nouveau fil posé » | `ConcurrentQueue<SimCommand>` ([doc](https://learn.microsoft.com/en-us/dotnet/api/system.collections.concurrent.concurrentqueue-1)) ou `Channel<T>` borné avec `SingleReader = true` ([Channels](https://learn.microsoft.com/en-us/dotnet/core/extensions/channels)) | lock-free, multi-producteur, le sim draine au début de chaque tranche |
| sim → UI, état continu | niveaux des broches, LED, bus adresse/données, contenu LCD, registres | **snapshot** : objet préalloué, publié par `Interlocked.Exchange` ([doc](https://learn.microsoft.com/en-us/dotnet/api/system.threading.interlocked.exchange)) ; lecture de la dernière référence par `Volatile.Read` ([doc](https://learn.microsoft.com/en-us/dotnet/api/system.threading.volatile)) | l'UI veut le *dernier* état, pas tous les états intermédiaires |
| sim → UI, traces | échantillons pour l'oscilloscope | buffer circulaire SPSC (indices en `Volatile`), ou tableau d'échantillons décimés inclus dans le snapshot | volume élevé, perte tolérée |
| sim → UI, événements | « objectif atteint », « conflit sur le bus », « écriture captée » | `ConcurrentQueue<SimEvent>` | rares, aucun ne doit être perdu |

**Triple buffer sans allocation** (le schéma recommandé pour les snapshots) : trois instances `Snapshot` préallouées. Le sim écrit dans *back*, puis échange atomiquement *back* et *ready* (`Interlocked.Exchange`) et lève un drapeau « nouveau ». Dans `_Process`, l'UI échange *ready* et *front* si le drapeau est levé, puis lit *front* tranquillement. Aucune des deux parties n'attend l'autre, et rien n'est alloué. (Un double buffer avec `lock` est plus simple et suffit aussi : le verrou n'est pris qu'environ 60 fois par seconde, ce qui respecte la consigne « avoid locking too often (or for too long) » de [Using multiple threads](https://docs.godotengine.org/en/stable/tutorials/performance/using_multiple_threads.html).)

**Côté Godot**, un seul point de contact :

```csharp
public override void _Process(double delta)
{
    while (_sim.Events.TryDequeue(out var ev)) HandleEvent(ev);   // rares
    if (_sim.TryAcquireLatest(ref _front))                         // triple buffer
        ApplySnapshot(_front);   // compare à l'état affiché, QueueRedraw() / SelfModulate seulement si changé
}
```

Pourquoi ne pas utiliser `CallDeferred` depuis le thread sim : la bibliothèque n'a pas de dépendance Godot, donc pas de `GodotObject` à appeler. Chaque appel construit aussi un `Callable` et marshale des `Variant` ([Callable.cs @4.8-stable](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/glue/GodotSharp/GodotSharp/Core/Callable.cs)). Enfin, à 1 MHz, un appel par événement inonderait la file. Le *polling* dans `_Process` est plus simple, borné et testable. `CallDeferred` reste acceptable pour un événement rare émis par du code **Godot** tournant hors du thread principal.

### 2.5 Pièges GC et interop en Godot C#

- **Le GC suspend tous les threads managés**, y compris le thread sim : « all managed threads are suspended except for the thread that triggered the garbage collection » ([GC fundamentals](https://learn.microsoft.com/en-us/dotnet/standard/garbage-collection/fundamentals)). La boucle chaude du CPU 6502 doit être **sans allocation** : état en `struct` et tableaux préalloués, pas de LINQ, pas de closures, pas de `string` ni de boxing par cycle, événements en `struct`. Si des pauses restent visibles, `GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency` supprime les GC gen2 bloquants (heap plus gros, nécessite le GC background) ([Latency modes](https://learn.microsoft.com/en-us/dotnet/standard/garbage-collection/latency)).
- **`await` dans le code Godot revient sur le thread principal, au plus tôt à la frame suivante.** Godot installe un `GodotSynchronizationContext` dont la file est vidée par `ScriptManagerBridge.FrameCallback`, appelé par `CSharpLanguage::frame()` à chaque frame ([GodotSynchronizationContext.cs](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/glue/GodotSharp/GodotSharp/Core/GodotSynchronizationContext.cs), [GodotTaskScheduler.cs](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/glue/GodotSharp/GodotSharp/Core/GodotTaskScheduler.cs), [ScriptManagerBridge.cs](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/glue/GodotSharp/GodotSharp/Core/Bridge/ScriptManagerBridge.cs), [csharp_script.cpp](https://github.com/godotengine/godot/blob/4.8-stable/modules/mono/csharp_script.cpp)). Ne pas `await` dans la boucle de simulation. Dans la bibliothèque pure, utiliser `ConfigureAwait(false)` si elle expose de l'async. `SynchronizationContext.Send` depuis un autre thread **bloque** jusqu'à la prochaine frame.
- **Ne jamais garder de `GodotObject` dans la bibliothèque sim.** Les objets Godot vivent côté natif, et toute opération sur un objet ou une collection Godot passe par du marshaling ([C# collections](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_collections.html)). La séparation « bibliothèque pure » règle le problème par construction.
- Arrêt propre : `Join()` du thread sim avant la libération des nœuds (`_ExitTree`). `IsBackground = true` évite qu'un thread oublié bloque la sortie du processus ([Thread.IsBackground](https://learn.microsoft.com/en-us/dotnet/api/system.threading.thread.isbackground)).
- Le thread de rendu séparé (`Rendering > Driver > Thread Model = Separate`) a des bugs connus selon la doc ([Thread-safe APIs](https://docs.godotengine.org/en/stable/tutorials/performance/thread_safe_apis.html)). Garder le modèle par défaut.

---

## 3. Traduction (i18n)

### 3.1 Godot depuis C#

- `Tr("KEY")` sur tout `GodotObject` (donc tout nœud). `TrN(singulier, pluriel, n)` pour les pluriels, avec un contexte optionnel ([Internationalizing games](https://docs.godotengine.org/en/stable/tutorials/i18n/internationalizing_games.html), [Object](https://docs.godotengine.org/en/stable/classes/class_object.html)). Hors d'un objet : `TranslationServer.Translate(key)`.
- Changer de langue : `TranslationServer.SetLocale("fr")`, par défaut `OS.GetLocaleLanguage()` ([Internationalizing games](https://docs.godotengine.org/en/stable/tutorials/i18n/internationalizing_games.html)). Test rapide : `godot --language fr`, ou la propriété Locale > Test (à vider avant de committer).
- Les `Label` et `Button` se traduisent **automatiquement** si leur texte est une clé. `AutoTranslateMode = Disabled` coupe ce comportement (par exemple pour un nom de puce, ou une valeur hexadécimale affichée) ([Node](https://docs.godotengine.org/en/stable/classes/class_node.html)).
- **Texte dessiné dans `_Draw()`** (étiquettes de broches, légendes de l'oscilloscope) : utiliser `Atr()` / `AtrN()`, prévus pour « custom drawn text », et appeler `QueueRedraw()` sur `NotificationTranslationChanged`, qui est envoyée quand la locale change ([Node](https://docs.godotengine.org/en/stable/classes/class_node.html)).
- Placeholders : la doc recommande des **placeholders nommés** pour que les traducteurs puissent réordonner ([Internationalizing games](https://docs.godotengine.org/en/stable/tutorials/i18n/internationalizing_games.html)). En C# : `Tr("OBJ_WRITE_AT").Replace("{addr}", …)` ou un petit helper de formatage nommé. Éviter `{0}`, qui n'est pas parlant pour un traducteur.
- La pseudolocalisation (paramètres avancés) allonge et accentue toutes les chaînes. Elle permet de tester l'UI avant toute traduction réelle ([Internationalizing games](https://docs.godotengine.org/en/stable/tutorials/i18n/internationalizing_games.html)).

### 3.2 CSV ou PO

- **CSV** ([Localization using spreadsheets](https://docs.godotengine.org/en/stable/tutorials/i18n/localization_using_spreadsheets.html)) : première colonne = clés (sensibles à la casse), une colonne par locale (`en`, `fr`…), colonnes `_xxx` ignorées (commentaires pour traducteurs). Depuis **4.6**, colonnes spéciales `?context` et `?plural`. Fichier en UTF-8 **sans BOM**. Un CSV importé n'est **pas** enregistré automatiquement : il faut l'ajouter dans la liste des traductions du projet (Project Settings > Localization).
- **PO** ([Localization using gettext](https://docs.godotengine.org/en/stable/tutorials/i18n/localization_using_gettext.html)) : un fichier par locale (meilleurs diffs git), outils standard (Poedit, Weblate), `msgctxt` et pluriels natifs. Mais **la génération de POT de Godot ne scanne que les scènes et le GDScript, pas le C#**. Il faudrait un `EditorTranslationParserPlugin`, ou maintenir le catalogue à la main.

**Recommandation** : démarrer en **CSV à clés** (`STAGE1_GOAL_CLOCK`, `PART_6502_NAME`…) avec une seule colonne `en`. Un seul fichier, pas d'outil gettext, et les clés sont stables même quand le texte anglais change. Passer au PO le jour où des traducteurs externes arrivent. La migration est mécanique, car le code n'utilise que des clés.

### 3.3 Garder la bibliothèque pure traduisible

La bibliothèque sim n'a pas de dépendance Godot, donc pas de `Tr()`. Règle : **elle ne produit jamais de texte destiné au joueur**. Elle produit des messages structurés :

```csharp
// Dans la bibliothèque pure
public readonly record struct SimMessage(string Key, MessageArgs Args, Severity Severity);
// ex. new SimMessage("MSG_BUS_CONFLICT", MessageArgs.Of(("addr", 0x6000), ("chips", "ROM,RAM")), Severity.Warning)
```

- Les clés sont des constantes (`static class MessageKeys { public const string BusConflict = "MSG_BUS_CONFLICT"; }`). Les tests de la bibliothèque vérifient la clé et les arguments, pas une phrase.
- La couche Godot fait `Tr(msg.Key)`, puis remplace les placeholders nommés par des valeurs **formatées côté UI** (hexadécimal, unités, nombres selon la locale). C'est aussi là que `TrN` choisit le pluriel à partir d'un argument `count`.
- Un test (côté jeu) charge le CSV et vérifie que chaque constante de `MessageKeys` y a une entrée `en`. Ce test remplace la génération de POT, qui ne voit pas le C#.
- Les `record struct` évitent les allocations sur le chemin sim. Les arguments restent primitifs et c'est l'UI qui les met en forme.
- Les textes de contenu (objectifs, scénarios de stage) peuvent vivre comme données (clés dans des fichiers de stage), chargées et traduites par la couche Godot.

---

## Questions ouvertes à valider par prototype

- Mesurer le nombre de draw calls d'une breadboard complète sur 4.8 (`DrawRect` contre `DrawCircle` pour les trous, shader de grille) : les chiffres de batching viennent d'une PR de 2024.
- Mesurer la gigue du cadencement 1 MHz par tranches sous Windows (`Thread.Sleep(1)` a une résolution d'environ 1 ms ou plus, ce qui peut imposer `SpinWait` ou des tranches plus longues).
