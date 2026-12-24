# Que lit-on sur un bus de données que rien ne pilote ?

Recherche pour le ticket #297 (carte #295). Faite le 2026-12-22.

Conventions : **[source]** = lu dans le document cité ; **[déduit]** = calcul ou raisonnement à partir des sources ; **[non vérifié]** = ni l'un ni l'autre. Ce document donne des faits, sans recommandation pour le jeu.

## Réponses courtes

- Une ligne CMOS que rien ne pilote est un petit condensateur : elle garde sa tension jusqu'à ce que les courants de fuite la déplacent. Durée garantie par les fiches, sans maintien : quelques microsecondes. Au-delà, rien n'est garanti.
- Le W65C02S : sa fiche ne mentionne aucun maintien sur D0-D7.
- Le W65C22**S** (VIA), lui, en a un sur D0-D7, même quand il n'est pas sélectionné. Le W65C22**N** n'en a pas. La variante du montage de la vidéo n'est pas connue.
- Le `rts` de l'étape 5 lit `$8D`, `$8D` si le dernier octet est retenu (maintien, ou fuites assez faibles). C'est ce que montre la vidéo.
- Les émulateurs font l'un de trois choix : dernier octet du bus, constante, ou pas de zone vide du tout.

## 1. Trace du `jsr` et du `rts`, cycle par cycle

Séquence des accès du 65C02 : [SingleStepTests, `wdc65c02/v1/20.json`](https://github.com/SingleStepTests/65x02/blob/main/wdc65c02/v1/20.json) et [`60.json`](https://github.com/SingleStepTests/65x02/blob/main/wdc65c02/v1/60.json) (jeux de tests produits par une implémentation, pas une fiche WDC). Adresses et octets : [transcription de l'étape 5](../transcripts/stage-5.md), sections « Stepping through the code » et « Identifying the crash cause ».

### `jsr $805D` en `$800C` (S = `$24`)

| Cycle | Adresse | Accès | Qui pilote | Octet |
|---|---|---|---|---|
| 1 | `$800C` | lecture de l'opcode | ROM | `$20` |
| 2 | `$800D` | lecture de l'adresse basse | ROM | `$5D` |
| 3 | `$0124` | lecture interne de la pile | personne | `$5D` retenu **[déduit]** |
| 4 | `$0124` | écriture de PCH | CPU | `$80` |
| 5 | `$0123` | écriture de PCL | CPU | `$0E` |
| 6 | `$800E` | lecture de l'adresse haute | ROM | `$80` |

La vidéo annonce « 0E » puis parle de l'adresse de retour « 800E », ce qui concorde. Elle ne donne pas la valeur lue au cycle 3.

### `rts` en `$806F`

| Cycle | Adresse | Accès | Qui pilote | Octet prédit avec rétention | Vidéo |
|---|---|---|---|---|---|
| 1 | `$806F` | opcode | ROM | `$60` | `$60` |
| 2 | `$8070` | lecture factice de l'octet suivant | ROM | `$8D` (début de la sous-routine suivante, un `sta`) | `$8D` |
| 3 | `$0122` | lecture factice de la pile | personne | `$8D` | lecture, `$8D` |
| 4 | `$0123` | dépile PCL | personne | `$8D` | `$8D` |
| 5 | `$0124` | dépile PCH | personne | `$8D` | `$8D` |
| 6 | `$8D8D` | lecture factice à l'adresse dépilée | ROM (miroir) | contenu de la ROM | saut vers `$8D8D` |

- Le dernier octet **piloté** avant les dépilements n'est pas l'opcode `$60` mais l'octet de la lecture factice du cycle 2. Le `$8D8D` vient de là **[déduit]**, et la vidéo concorde.
- Les `$80` et `$0E` écrits par le `jsr` sont perdus : des centaines de lectures de ROM sont passées depuis, et aucune puce ne les a mémorisés.
- La vidéo est avancée à la main, avec l'Arduino branché sur le bus. L'auteur dit que le processeur lit « whatever happens to be on the bus ».
- La rétention doit durer 3 cycles d'horloge : de la fin du pilotage par la ROM (fin du cycle 2) à l'échantillonnage du cycle 5 **[déduit]**.

## 2. Pourquoi le bus garde l'octet, et combien de temps

Une entrée CMOS ne consomme presque rien. Quand toutes les sorties d'une ligne sont en haute impédance, la charge reste sur les capacités de la ligne et ne part que par les fuites. La tension dérive de ΔV en `t = C·ΔV / I` **[déduit]**. La [wiki NESdev](https://www.nesdev.org/wiki/Open_bus_behavior) donne la même explication pour la NES.

### Capacités

| Élément sur une ligne D*n* | Capacité | Source |
|---|---|---|
| W65C02S | 5 pF max | [fiche W65C02S](https://www.westerndesigncenter.com/wdc/documentation/w65c02s.pdf), table 6-2 (une seule ligne de valeur pour Cin et Cts) |
| AT28C256 (sortie) | 8 pF typ, 12 pF max | [fiche AT28C256](https://ww1.microchip.com/downloads/en/DeviceDoc/doc0006.pdf), §13 |
| W65C22 | 5 pF max | [fiche W65C22](https://www.westerndesigncenter.com/wdc/documentation/w65c22.pdf), tables 4-2a et 4-2b |
| Breadboard | environ 2 à 5 pF par bande de 5 trous voisine | [mesure publiée sur le forum DigiKey](https://forum.digikey.com/t/the-real-impact-of-breadboard-capacitance-on-prototype-designs/38817) (source secondaire) |
| Fils, broche de l'ATmega2560 | pas de valeur sourcée | **[non vérifié]** ; aucune capacité de broche d'E/S trouvée dans la fiche ATmega2560 |

Pour le calcul : **C = 40 pF** par ligne, hypothèse d'ordre de grandeur **[non vérifié]**. Les durées sont proportionnelles à C.

### Fuites

| Puce | Maximum | Typique | Source |
|---|---|---|---|
| W65C02S, D0-D7 à l'état haute impédance | ±20 nA | non publié | [fiche W65C02S](https://www.westerndesigncenter.com/wdc/documentation/w65c02s.pdf), table 6-2 |
| AT28C256, I/O (I<sub>LO</sub>) | 10 µA | non publié | [fiche AT28C256](https://ww1.microchip.com/downloads/en/DeviceDoc/doc0006.pdf), §8 |
| W65C22N | ±20 nA (ligne « Input Leakage Current ») | non publié | [fiche W65C22](https://www.westerndesigncenter.com/wdc/documentation/w65c22.pdf), table 4-2a |
| ATmega2560, broche d'E/S | 1 µA (valeur absolue) | non publié | [fiche ATmega2560](https://ww1.microchip.com/downloads/en/devicedoc/atmel-2549-8-bit-avr-microcontroller-atmega640-1280-1281-2560-2561_datasheet.pdf), caractéristiques DC |

Aucune de ces fiches ne donne de fuite **typique**. Les fuites réelles à température ambiante sont d'ordinaire très inférieures aux maximums garantis **[non vérifié]**.

### Marge de tension

Le W65C02S exige au moins 0,7·VDD pour un 1 et au plus 0,3·VDD pour un 0 sur D0-D7 ([table 6-2](https://www.westerndesigncenter.com/wdc/documentation/w65c02s.pdf)), soit 3,5 V et 1,5 V sous 5 V. En supposant que la ROM pilote près des rails (sortie CMOS presque sans charge, **[déduit]**), la marge est **ΔV = 1,5 V** dans les deux sens. Le seuil réel de basculement laisse sans doute plus de marge **[non vérifié]**.

### Calcul

Charge disponible : Q = C·ΔV = 40 pF × 1,5 V = 60 pC **[déduit]**.

| Fuite totale supposée | Origine | Durée de rétention |
|---|---|---|
| 11 µA | somme des maximums, avec Arduino | 5,5 µs |
| 10 µA | somme des maximums, sans Arduino | 6 µs |
| 1 µA | maximum de l'Arduino seul | 60 µs |
| 40 nA | maximums CPU + VIA N (sans la ROM) | 1,5 ms |
| 1 nA | hypothèse « typique », non sourcée | 60 ms |
| 10 pA | hypothèse très favorable, non sourcée | 6 s |

| Horloge | Durée à tenir (3 cycles) | Fuite maximale admissible | Garanti par les fiches sans maintien ? |
|---|---|---|---|
| 1 MHz | 3 µs | 20 µA | oui (11 µA < 20 µA ; il suffit de C ≥ 22 pF) |
| 500 Hz | 6 ms | 10 nA | non |
| 10 Hz | 0,3 s | 200 pA | non |
| Pas à pas (1 s par cycle, hypothèse) | 3 s | 20 pA | non |

Tout ce tableau est **[déduit]**. « Non garanti » ne veut pas dire « perdu » : la durée réelle dépend des fuites réelles, qu'aucune fiche ne donne.

- **Vers quoi dérive un bit ?** Les fiches ne donnent que la grandeur des fuites (±), pas leur sens. La valeur finale peut différer d'un bit à l'autre et d'un montage à l'autre **[déduit]**.
- **Arduino sur le bus** : il ajoute une capacité (rétention un peu plus longue) et une fuite jusqu'à 1 µA (rétention plus courte). Ses broches en entrée ne pilotent rien **[déduit]**.
- **Couplage** : sur une breadboard, les fronts des lignes voisines (adresses, horloge) peuvent perturber une ligne flottante **[déduit, non quantifié]**.

## 3. Maintien interne (*bus holding*)

- **W65C02S** : la [fiche](https://www.westerndesigncenter.com/wdc/documentation/w65c02s.pdf) ne mentionne aucun dispositif de maintien ; D0-D7 y ont une fuite de ±20 nA à l'état haute impédance (table 6-2). Un maintien se verrait comme un courant de l'ordre du µA : il n'y en a donc pas **[déduit]**. La [note AN-002](https://westerndesigncenter.com/wdc/AN-002_W65C02S_Replacements.php) n'en parle pas non plus.
- **W65C22S** : toutes les broches sauf PHI2 ont un maintien ([fiche](https://www.westerndesigncenter.com/wdc/documentation/w65c22.pdf), §5.3 ; [AN-004](https://westerndesigncenter.com/wdc/AN-004_W65C22S_Replacements.php)). Pour D0-D7, la fiche dit : « in case the bus tries to float, the data bus will be held in its previous state ». Courant de maintien sous 5 V : 3 à 9 µA à 0,8·VDD, 8 à 20 µA à 0,2·VDD (table 4-2b).
- **W65C22N**, 6522 NMOS, G65SC22, R65C22 : pas de maintien ([§5.3](https://www.westerndesigncenter.com/wdc/documentation/w65c22.pdf), [AN-004](https://westerndesigncenter.com/wdc/AN-004_W65C22S_Replacements.php)).

Avec un W65C22S alimenté sur le bus, l'octet tient sans limite de durée, horloge arrêtée comprise, tant que les fuites restent sous le courant de maintien **[déduit]**. Sur le papier, le maximum de l'AT28C256 (10 µA) dépasse le maintien minimal côté haut (3 µA) ; en pratique, les fuites sont sans doute bien plus faibles **[non vérifié]**.

## 4. Ce que lit le `rts` de l'étape 5

| Cas | Lu en `$0123` / `$0124` |
|---|---|
| W65C22S sur le bus | `$8D` / `$8D`, à toute fréquence **[déduit]** |
| Sans maintien, 1 MHz | `$8D` / `$8D` **[déduit]**, garanti par les maximums des fiches |
| Sans maintien, 500 Hz et moins | `$8D` si les fuites réelles sont sous les seuils du tableau ; sinon des bits dérivent, sans valeur prévisible à partir des fiches **[déduit]** |

La vidéo lit `$8D` en avançant à la main. Cela implique soit un maintien (VIA S), soit des fuites réelles de quelques dizaines de picoampères au plus par ligne **[déduit]**. La vidéo ne permet pas de trancher.

## 5. Ce que font les simulateurs et émulateurs

| Logiciel | Lecture d'une adresse vide | Source |
|---|---|---|
| Mesen2 (NES) | dernier octet passé sur le bus : chaque lecture et écriture le mémorise | [`NesMemoryManager.cpp`](https://github.com/SourMesen/Mesen2/blob/master/Core/NES/NesMemoryManager.cpp), [`OpenBusHandler.h`](https://github.com/SourMesen/Mesen2/blob/master/Core/NES/OpenBusHandler.h) |
| NES (matériel, référence des émulateurs) | dernier octet du bus, souvent l'octet haut de l'adresse | [wiki NESdev](https://www.nesdev.org/wiki/Open_bus_behavior) |
| VICE (C64, zone d'E/S sans source) | dernier octet lu par la puce vidéo pendant l'autre phase de l'horloge | [`c64io.c`](https://github.com/VICE-Team/svn-mirror/blob/main/vice/src/c64/c64io.c), [`vicii-phi1.c`](https://github.com/VICE-Team/svn-mirror/blob/main/vice/src/vicii/vicii-phi1.c) |
| MAME, cas général | constante : 0 ou tout à 1, choisie par machine (`unmap_value_low` / `high`) | [`addrmap.h`](https://github.com/mamedev/mame/blob/master/src/emu/addrmap.h), [`emumem.cpp`](https://github.com/mamedev/mame/blob/master/src/emu/emumem.cpp) |
| MAME, Apple II | *floating bus* propre à la machine : l'octet que la vidéo est en train de lire | [`apple2.cpp`](https://github.com/mamedev/mame/blob/master/src/mame/apple/apple2.cpp), `read_floatingbus` |
| py65 | pas de zone vide : 64 Kio initialisés à 0 | [`memory.py`](https://github.com/mnaberez/py65/blob/master/py65/memory.py) |
| perfect6502 | programme d'exemple : 64 Kio de RAM. Au niveau des transistors, un nœud isolé garde son état | [`perfect6502.c`](https://github.com/mist64/perfect6502/blob/master/perfect6502.c), [`netlist_sim.c`](https://github.com/mist64/perfect6502/blob/master/netlist_sim.c) |
| SingleStepTests | hors sujet : les tests supposent 64 Kio de RAM | [README wdc65c02](https://github.com/SingleStepTests/65x02/tree/main/wdc65c02) |

Pour comparaison, le jeu tire aujourd'hui un bit au hasard à **chaque lecture** d'une entrée flottante (`PartSlot.Read`, [`PartSlot.cs`](../../src/RetroComputer.Simulation/PartSlot.cs)) : il ne retient rien.

## Non vérifié

- La variante du VIA (W65C22S ou N) dans le montage de la vidéo.
- Les fuites typiques : aucune fiche consultée n'en publie.
- La capacité réelle d'une ligne (40 pF supposés), dont celle d'une broche de l'ATmega2560.
- La durée d'un cycle en pas à pas (1 s supposée).
- Le sens de dérive des bits et l'effet du couplage entre lignes.
- Aucune mesure sur un montage réel.
- Les émulateurs : sources lues sur la branche principale le 2026-12-22, non exécutées.
