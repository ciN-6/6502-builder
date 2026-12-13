# Assembleur intégré : bibliothèque existante ou sous-ensemble maison ?

Recherche pour le ticket #4 (enfant de la carte #1). Recherche faite le 2026-12-12.

## Question

Le joueur écrit de l'assembleur 6502/65C02 dans le jeu, dans la syntaxe vasm `oldstyle` utilisée par `Docs/scenarios.md`.
Existe-t-il une bibliothèque C# (.NET 8 ou plus) maintenue, sous licence compatible avec un jeu open source, qui assemble cette syntaxe et donne des erreurs avec numéro de ligne ? Sinon, faut-il écrire un sous-ensemble ?

## Réponse courte

Aucune bibliothèque C# n'assemble la syntaxe vasm `oldstyle`. Le meilleur candidat C#, **6502.Net** (MIT, actif, API utilisable comme bibliothèque, erreurs avec ligne et colonne), parle un dialecte TASS. Il lui manque `.asciiz` et il refuse `.byte "chaîne"`. Il n'impose pas l'indentation des instructions, sa sortie par défaut a un en-tête Commodore, et il embarque Z80, 8086, 6809 et d'autres processeurs. **vasm** lui-même est en C, et sa licence interdit de distribuer une version modifiée. Il ne peut donc pas être lié comme bibliothèque, seulement lancé comme exécutable externe.

**Recommandation : écrire un petit assembleur maison** qui couvre exactement le sous-ensemble ci-dessous, dans la bibliothèque cœur (C# pur, sans Godot). Le vrai vasm sert d'oracle dans les tests : mêmes sources, mêmes octets. Le sous-ensemble est petit : 5 formes de ligne, 3 directives, `=`, deux opérateurs d'expression et les modes d'adressage du 65C02. On l'estime à environ 1 000 à 1 500 lignes plus les tests. L'assembleur peut aussi partager la table des opcodes avec l'émulateur CPU et produire la table adresse → ligne dont le débogueur pas à pas aura besoin.

## Sous-ensemble de syntaxe réellement utilisé

Sources : `Docs/scenarios.md`, `Docs/transcripts/` et les fichiers source publiés par Ben Eater, que les vidéos utilisent ([blink.s](https://eater.net/downloads/blink.s), [hello-world.s](https://eater.net/downloads/hello-world.s), [hello-world-final.s](https://eater.net/downloads/hello-world-final.s), [keyboard.s](https://eater.net/downloads/keyboard.s)). Les autres programmes (bin-to-dec, interruptions, timer, série, SPI, UART) ne sont pas publiés sous forme de fichier. Leur syntaxe est reconstituée à partir des scénarios et des transcriptions.

### Options de l'assembleur

| Option | Rôle | Où |
|---|---|---|
| `-Fbin` | sortie binaire brute, de l'adresse la plus basse à la plus haute, trous remplis de `$00` (image de 32 768 octets de `$8000` à `$FFFF`) | Stage 3, étapes 3 et 6 à 7 ; transcription stage 3 |
| `-dotdir` | les directives s'écrivent avec un point (`.org`, `.word`). Sans cette option, vasm répond « unknown mnemonic » | Stage 3, étape 6 ; transcription stage 3 |
| `-c02` | accepte les instructions 65C02 (`phx`, `plx`, `trb`, `tsb`) | Stage 18, étape 13 ; transcription stage 18 |
| sortie `a.out` | nom de fichier par défaut | transcription stage 3 |

Dans le jeu, `-Fbin` et `-dotdir` peuvent être implicites. `-c02` peut l'être aussi : la puce est un W65C02S dès le stage 1. On peut aussi en faire un réglage, si le stage 18 doit reproduire l'erreur « instruction inconnue » sans cette option.

### Forme des lignes

- Commentaire : `;` jusqu'à la fin de la ligne (`lda #%11111111 ; Set all pins on port B to output`).
- Étiquette : un identifiant en **colonne 1**, suivi de `:` (Ben Eater met toujours le deux-points : `reset:`, `loop:`, `lcdbusy:`).
- Étiquette suivie d'une directive sur la même ligne : `message: .asciiz "Hello, world!"`, `number: .word 1729`.
- Instruction ou directive : **précédée d'au moins un espace ou une tabulation**. Le stage 3, étape 5, en fait un point pédagogique : en colonne 1, vasm `oldstyle` lit le mot comme une étiquette.
- Définition de symbole : `NOM = expression` en colonne 1 (`PORTB = $6000`, `E = %10000000`, `value = $0200`, `kb_buffer = $0200`, `ticks = $00`).
- Lignes vides.

### Identifiants

Lettres, chiffres et `_`, en minuscules ou en majuscules : `lcd_instruction`, `keymap_shifted`, `kb_wptr`, `T1CL`, `ACIA_DATA`, `RELEASE`. Les mnémoniques sont écrits en minuscules dans les sources. Rien n'utilise d'étiquettes locales ni de différence de casse entre deux symboles.

### Littéraux

| Forme | Exemples |
|---|---|
| hexadécimal `$` | `$ff`, `$6002`, `$fffc`, `$0a`, `$00000001` (zéros de tête acceptés, dans `hello-world-final.s`) |
| binaire `%` | `%11111111`, `%00111000`, `%01000000` |
| décimal | `0`, `1`, `10`, `16`, `25`, `255`, `1729` |
| caractère | `#"H"`, `#","`, `#" "`, `#"!"` (hello-world.s), `adc #"0"` (stage 10), `"*"` (stage 20) |
| chaîne entre `"` | `"Hello, world!"`, `"????????????? `?"` |
| chaîne entre `'` | `'??"?{+?????}?|??'` (keyboard.s, pour inclure un `"`) |

Le stage 3, étape 4, montre qu'un nombre sans `$` est décimal : `sta 6002` vise `$1772`.

### Expressions

- Symbole ou nombre seul : `sta PORTB`, `.word reset`.
- OU bit à bit `|` entre parenthèses : `lda #(RW | E)`, `lda #(RS | E)`.
- Addition `+` : `lda number + 1`, `ora value + 1`, `inc ticks + 1` (stages 10, 16, 17 ; les transcriptions disent « value plus one », « ticks plus one »).
- Pas d'opérateurs `<` et `>` (octet bas et octet haut), pas de `*` (compteur de programme), pas de macros, de `include` ni d'assemblage conditionnel.

### Directives

| Directive | Arguments vus |
|---|---|
| `.org` | `$8000`, `$fffc`, `$fffa`, `$fd00` |
| `.word` | étiquette (`reset`, `nmi`, `irq`, `keyboard_interrupt`) ou nombre (`$8000`, `$0000`, `1729`) ; une valeur par ligne |
| `.byte` | caractère (`"H"`, stage 9), chaînes de plusieurs caractères et listes mixtes : `.byte "??'?[=????",$0a,"]?\??"` (keyboard.s) |
| `.asciiz` | une chaîne, terminée par `$00` |

Remarque : dans `"]?\??"`, la barre oblique inverse doit produire l'octet `\`. Il faudra vérifier avec vasm s'il la traite comme un échappement.

### Instructions et modes d'adressage

| Mode | Instructions vues |
|---|---|
| implicite | `txs`, `inx`, `iny`, `dex`, `tax`, `txa`, `tay`, `tya`, `pha`, `pla`, `rts`, `rti`, `cli`, `sei`, `clc`, `sec`, `nop` ; 65C02 : `phx`, `plx` |
| accumulateur (sans opérande) | `ror`, `rol`, `lsr` |
| immédiat `#` | `lda`, `ldx`, `ldy`, `and`, `ora`, `eor`, `cmp`, `adc`, `sbc` |
| page zéro (choisie automatiquement quand l'adresse tient sur un octet) | `lda $ff` donne `A5` (stage 3, étape 4) ; `ticks` à `$00`, `kb_wptr` à `$0000` |
| absolu | `lda`, `sta`, `ora`, `cmp`, `sbc`, `bit`, `inc`, `dec`, `ror $0200`, `rol value`, `jmp`, `jsr` ; 65C02 : `trb PORTA`, `tsb PORTA` |
| absolu indexé `,x` et `,y` | `lda message,x`, `lda keymap, x` (espace après la virgule), `sta kb_buffer, x`, `lda message,y` (push_char, stage 10, reconstitué) |
| relatif | `bne`, `beq`, `bcc`, `bvc`, `bvs` |

Non vus : `(zp),y`, `(zp,x)`, `(abs)`, `bra`, `stz`, les instructions WDC `rmb`, `smb`, `bbr`, `bbs`, `stp`, `wai`. Le code du stage 16 (compensation de température BME280) n'est pas publié. Il pourrait utiliser d'autres modes : à vérifier au moment d'écrire ce stage. Ajouter `(zp),y` et `bra` dès le départ coûte peu.

### Sémantique à reproduire

- Deux passes : étiquettes utilisées avant d'être définies (`.word reset`, `jsr lcd_instruction`).
- Choix page zéro ou absolu : vasm optimise en page zéro dès que possible ([manuel vasm, module 6502](http://sun.hasenbraten.de/vasm/release/vasm.html)). Pour une référence en avant, il faut une règle stable (vasm fait plusieurs passes).
- Branche hors de portée (±127) : erreur. vasm a `-opt-branch` pour la transformer en saut, mais les sources ne l'utilisent pas.
- Image `-Fbin` : de la plus petite à la plus grande adresse écrite, trous à `$00`. C'est ce qui donne exactement 32 768 octets au stage 3.

## Options comparées

| Option | Maintenance | Licence | Couverture de la syntaxe | Erreurs | Intégration |
|---|---|---|---|---|---|
| **vasm** (C) | active : 2.0f, 10 juillet 2026 | propriétaire gratuite : usage et redistribution libres **sans modification** ; interdiction de distribuer une version modifiée ; interdiction d'usage pour entraîner de l'IA | 100 % (c'est la référence) | texte sur la sortie d'erreur, avec numéro de ligne, à analyser | exécutable externe seulement (le transformer en bibliothèque serait une modification), un binaire par plateforme |
| **6502.Net** v5 (C#) | active : v5.0 publiée le 24 avril 2026, dernier commit le 15 novembre 2026 | MIT | partielle : `.org` (déprécié), `.word`, `.byte` ok ; **pas de `.asciiz`** (`.cstring` à la place) ; `.byte "abc"` refusé (il faut `.string`) ; pas d'indentation imposée ; insensible à la casse ; `:` sépare aussi deux instructions ; 65C02 avec `.cpu "65C02"` | `CompileError` structurée : fichier, ligne, colonne, texte de la ligne | bibliothèque `Sixty502DotNet.Shared`, `Assembler.Assemble(...)` donne un `AssemblyResult` (octets, erreurs, avertissements) ; lecteur de source abstrait (`ISourceFactory`) ; aucune dépendance ; **pas sur NuGet** (à vendre en sous-module ou en fork) ; cible **net10.0** ; sortie par défaut `cbm` avec en-tête de 2 octets, `flat` à choisir |
| **Asm6502** (xoofx, C#) | dernière version 4.0.2, 28 octobre 2025 | BSD-2-Clause | aucune : c'est une API C# fluide (`asm.LDA(...)`), sans analyseur de texte ; 6502 et 6510 seulement | sans objet | NuGet, net8.0, NativeAOT |
| **js65.interop** | 2.3.6, 1er décembre 2026 | non indiquée sur la page NuGet | syntaxe ca65 modifiée, orientée patch de ROM existante | non documenté | cœur TypeScript exécuté depuis C# |
| **Patcher6502** (fork de 6502.Net) | abandonné : dernier push le 10 septembre 2018 | non déclarée | dialecte cc65 | — | — |
| **Sous-ensemble maison** (C#) | à notre charge | celle du projet | exactement le sous-ensemble ci-dessus, règles vasm comprises | à nous : ligne, colonne, messages pensés pour le joueur, émis en clés traduisibles | dans la bibliothèque cœur, net8+, sans dépendance |

### vasm

- Gère officiellement la famille 6502, 65C02 compris, et la syntaxe « Old 8-bit style » ([page vasm](http://sun.hasenbraten.de/vasm/)).
- `-c02` active toutes les instructions 65C02, et `-wdc02` y ajoute RMB, SMB, BBR, BBS, STP et WAI ([manuel, module 6502](http://sun.hasenbraten.de/vasm/release/vasm.html)).
- Licence, section 1.3 du manuel : l'usage, la copie et la distribution du logiciel sous sa forme non modifiée sont libres. Deux restrictions : la publication ou la distribution d'une version modifiée est interdite, et l'usage du logiciel pour entraîner ou améliorer des algorithmes d'apprentissage automatique aussi. Ce n'est pas une licence open source au sens OSI. Livrer un binaire vasm intact avec le jeu est permis. L'adapter (sortie structurée, bibliothèque partagée, messages traduits) ne l'est pas.
- Conséquence : il faudrait lancer un processus par assemblage, analyser du texte d'erreur en anglais et compiler un binaire par plateforme. Faisable, mais contraire à l'idée d'un cœur C# pur et testable.

### 6502.Net

- Assembleur croisé C# multi-processeurs (6502 et variantes, 65C02, 65816, 6800, 6809, 8080, 8086, Z80), sous licence MIT ([dépôt](https://github.com/informedcitizenry/6502.Net), [README](https://github.com/informedcitizenry/6502.Net/blob/master/README.md)).
- Son dialecte suit TASS et, dans une moindre mesure, ca65 ([GettingStarted.md](https://github.com/informedcitizenry/6502.Net/blob/master/Docs/GettingStarted.md)). Les étiquettes peuvent se passer de `:`, les commentaires sont `;` ou `//`, et `:` sépare aussi des instructions sur une même ligne.
- `.org` existe mais est marqué déprécié au profit de `* =`. Les trous sont remplis de 0 ([MemoryAndAddressing.md](https://github.com/informedcitizenry/6502.Net/blob/master/Docs/MemoryAndAddressing.md)).
- `.byte "hello"` est une erreur : les chaînes ont leurs propres directives (`.string`, `.cstring`) ([DataGeneration.md](https://github.com/informedcitizenry/6502.Net/blob/master/Docs/DataGeneration.md)). La table des mots-clés n'a ni `.asciiz` ni `.ascii` ([Keywords.cs](https://github.com/informedcitizenry/6502.Net/blob/master/Sixty502DotNet.Shared/Lex/Keywords.cs)).
- Format de sortie par défaut : `cbm` (adresse de chargement en tête). `flat` donne un binaire brut ([OutputAndListings.md](https://github.com/informedcitizenry/6502.Net/blob/master/Docs/OutputAndListings.md)).
- Erreurs au format `fichier(ligne:colonne): error: message`, avec la ligne soulignée ([Diagnostics.md](https://github.com/informedcitizenry/6502.Net/blob/master/Docs/Diagnostics.md)). En bibliothèque, `AssemblyResult.Errors` est une liste de `CompileError` avec `Line`, `Column` et `LineText` ([AssemblyResult.cs](https://github.com/informedcitizenry/6502.Net/blob/master/Sixty502DotNet.Shared/AssemblyResult.cs), [CompileError.cs](https://github.com/informedcitizenry/6502.Net/blob/master/Sixty502DotNet.Shared/Error/CompileError.cs)).
- Les deux projets ciblent `net10.0` ([Sixty502DotNet.Shared.csproj](https://github.com/informedcitizenry/6502.Net/blob/master/Sixty502DotNet.Shared/Sixty502DotNet.Shared.csproj)). Seule la ligne de commande est un paquet (`PackageId` `6502.Net`), et la recherche NuGet ne trouve ni `6502.Net` ni `Sixty502DotNet`.
- Pour l'utiliser avec les sources des scénarios, il faudrait : réécrire `.asciiz` en `.cstring` et `.byte "abc"` en `.string`, choisir `flat` et `65C02`, puis ajouter la règle d'indentation (ou y renoncer). Le joueur pourrait aussi écrire du TASS valide que vasm refuse, ce qui casse la promesse « le même code que dans la vidéo ».

### Asm6502 (xoofx)

- Bibliothèque C# légère pour le 6502 et le 6510 : assembleur et désassembleur fluides et typés, plus un émulateur CPU au cycle près. Compatible net8.0+ et NativeAOT, licence BSD-2-Clause ([README](https://github.com/xoofx/Asm6502/blob/main/readme.md), [NuGet](https://www.nuget.org/packages/Asm6502)).
- L'assembleur s'écrit en C# (appels de méthodes), il ne lit pas de texte source. Il ne connaît pas le 65C02. Hors sujet pour un éditeur dans le jeu.

### js65.interop

- « Patching assembler » pour le 6502, à la syntaxe ca65 modifiée, dont le cœur TypeScript est appelé depuis C#. Cible net8.0, net9.0 et net10.0 ([NuGet](https://www.nuget.org/packages/js65.interop)). Ni la syntaxe ni le but (modifier des ROM existantes) ne correspondent.

### Patcher6502

- Fork de 6502.Net qui visait la compatibilité cc65. Plus rien n'est poussé depuis 2018 ([dépôt](https://github.com/FiendsOfTheElements/Patcher6502), [NuGet 0.3.0](https://www.nuget.org/packages/Patcher6502)).

## Recommandation

Écrire un assembleur maison dans la bibliothèque cœur.

1. **Couverture exacte.** On implémente la grammaire ci-dessus, avec les règles de vasm `oldstyle` qui comptent pour la pédagogie : instruction indentée, colonne 1 = étiquette, `$` hexadécimal, choix automatique de la page zéro, image `-Fbin` remplie de zéros. Rien de plus, pour que tout ce qui assemble dans le jeu assemble aussi avec vasm.
2. **Erreurs faites pour le joueur.** Ligne, colonne et étendue, messages émis en clés traduisibles (le jeu démarre en anglais, i18n prévue), et des cas prévus pour les erreurs que les vidéos montrent : instruction en colonne 1, `.org` sans `-dotdir` si on garde ce réglage, `phx` sans 65C02, branche hors de portée, symbole inconnu.
3. **Une seule table d'opcodes.** L'émulateur et l'assembleur partagent la même description du 65C02 : mnémonique, mode, opcode, taille, cycles.
4. **Carte adresse → ligne.** L'assembleur la produit dès le départ, pour le pas à pas et le moniteur façon Arduino des scénarios.
5. **vasm comme oracle, pas comme dépendance.** Les tests assemblent les sources de référence (les quatre fichiers de Ben Eater plus un programme par stage) avec le vrai vasm (`-Fbin -dotdir -c02`) et comparent octet par octet. vasm reste un outil de développement, jamais distribué ni modifié, ce que sa licence permet.
6. **6502.Net en plan B et en lecture.** Si le périmètre grandit (macros, includes, conditionnel), 6502.Net est la seule base C# sérieuse. Sa licence MIT permet d'en reprendre du code avec attribution. Il faudrait alors une couche de compatibilité vasm et accepter la cible net10.0.

Ordre de grandeur : un analyseur de lignes, deux passes, un évaluateur d'expressions `+` et `|`, quatre directives et environ 210 opcodes 65C02, pour 1 000 à 1 500 lignes plus les tests.

## Points ouverts

- Faut-il garder `-dotdir` et `-c02` comme réglages visibles, pour rejouer les erreurs des stages 3 et 18, ou les activer d'office ?
- Les modes d'adressage du stage 16 (compensation BME280) restent inconnus : il faudra vérifier quand ce stage sera écrit.
- Échappements dans les chaînes (`\` dans keyboard.s) : comportement exact de vasm à vérifier avec l'oracle.
- Version de .NET : la documentation de Godot 4.8 indique que « Godot 4.8 requires .NET 10 or later » ([C# basics](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html)). La cible net10.0 de 6502.Net ne bloquerait donc pas le jeu. Elle forcerait seulement la bibliothèque cœur à monter en net10.0 elle aussi.

## Sources

- vasm, page d'accueil : http://sun.hasenbraten.de/vasm/
- vasm, manuel (licence 1.3, module `oldstyle` chap. 6, module 6502) : http://sun.hasenbraten.de/vasm/release/vasm.html
- 6502.Net, dépôt et documentation : https://github.com/informedcitizenry/6502.Net (Docs/*.md, `Sixty502DotNet.Shared/`)
- 6502.Net, versions : https://github.com/informedcitizenry/6502.Net/releases
- Asm6502 : https://github.com/xoofx/Asm6502, https://www.nuget.org/packages/Asm6502
- js65.interop : https://www.nuget.org/packages/js65.interop
- Patcher6502 : https://github.com/FiendsOfTheElements/Patcher6502, https://www.nuget.org/packages/Patcher6502
- Sources de Ben Eater : https://eater.net/downloads/blink.s, https://eater.net/downloads/hello-world.s, https://eater.net/downloads/hello-world-final.s, https://eater.net/downloads/keyboard.s
- Godot, C# basics : https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html
- Ce dépôt : `Docs/scenarios.md`, `Docs/transcripts/stage-3.md`, `stage-9.md`, `stage-10.md`, `stage-16.md`, `stage-17.md`, `stage-18.md`, `stage-20.md`
