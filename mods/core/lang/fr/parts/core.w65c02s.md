# W65C02S

Le W65C02S est la version moderne et entièrement statique du 6502 par WDC, le processeur de l'Apple II et du
Commodore 64. Il lit et écrit un octet à la fois sur un bus de données de 8 bits et atteint 64 Kio de mémoire
par un bus d'adresses de 16 bits. Il n'a ni mémoire ni horloge : les deux viennent des composants que vous lui reliez.

```pinout core.w65c02s
```

## Alimentation

[VDD](pin:core.w65c02s/8) reçoit le positif de l'alimentation et [VSS](pin:core.w65c02s/21) la masse. Le processeur
ne tourne que si VDD est haut et VSS est bas.

## Les bus

- **Bus d'adresses** : `A0` à `A15`. Le processeur les pilote, sauf quand [BE](pin:core.w65c02s/36) est bas : il les
  lâche alors.
- **Bus de données** : `D0` à `D7`. Une broche qui lit pendant un cycle et pilote le suivant.
- [RWB](pin:core.w65c02s/34) indique le sens des données : haut quand le processeur lit, bas quand il écrit.

## L'horloge

Le processeur reçoit son horloge sur [PHI2](pin:core.w65c02s/37). Un cycle de bus dure une période d'horloge :
l'adresse est posée pendant que PHI2 est bas, et la donnée est lue ou écrite pendant qu'il est haut. Les sorties
[PHI1O](pin:core.w65c02s/3) et [PHI2O](pin:core.w65c02s/39) répètent l'horloge pour les autres composants.

Le processeur étant statique, l'horloge peut être aussi lente que vous voulez, ou arrêtée : rien ne se perd pendant
qu'il attend. C'est pourquoi le [module d'horloge](part:core.clock-module) peut tourner à
{core.clock-module.grade.slow.frequency}, ou pas à pas.

Les temps à garder en tête, d'après la fiche de WDC sous 5 V :

| Quoi | Valeur |
|---|---|
| Horloge la plus rapide | 14 MHz, soit une période de 70 ns |
| Temps de montée et de descente de l'horloge | 5 ns au plus, mesurés entre environ 1,5 V et 3,5 V |
| Tension d'alimentation | 1,8 V à 5,25 V, 5 V étant la tension prévue pour 14 MHz |

Plus l'horloge est rapide, moins chaque composant des bus a de temps pour répondre. Un composant qui ne répond pas à
temps, comme une mémoire lente ou un écran LCD, fait lire n'importe quoi au processeur.

## Entrées qui restent hautes

Ces entrées agissent quand elles passent à l'état bas : un processeur qui tourne les maintient hautes.

| Broche | Nom | Effet à l'état bas |
|---|---|---|
| 2 | [RDY](pin:core.w65c02s/2) | Fige le processeur là où il est |
| 4 | [IRQB](pin:core.w65c02s/4) | Demande une interruption masquable |
| 6 | [NMIB](pin:core.w65c02s/6) | Demande une interruption non masquable |
| 36 | [BE](pin:core.w65c02s/36) | Lâche les bus d'adresses et de données |
| 38 | [SOB](pin:core.w65c02s/38) | Met l'indicateur de débordement à 1 |
| 40 | [RESB](pin:core.w65c02s/40) | Réinitialise le processeur ; il repart à l'adresse stockée en `$FFFC` |

## Reset et vecteurs

Maintenez RESB bas pendant au moins deux cycles d'horloge, puis relâchez-le : le processeur passe 7 cycles dans sa
séquence de reset, puis lit deux octets en `$FFFC` et `$FFFD`, le **vecteur de reset**, octet de poids faible
d'abord, et saute à cette adresse. De la même façon, les six derniers octets de la mémoire sont trois vecteurs :

| Adresse | Vecteur | Utilisé par |
|---|---|---|
| `$FFFA`/`$FFFB` | NMI | L'entrée [NMIB](pin:core.w65c02s/6), sur un front descendant |
| `$FFFC`/`$FFFD` | RESET | L'entrée [RESB](pin:core.w65c02s/40) et la mise sous tension |
| `$FFFE`/`$FFFF` | IRQ et BRK | L'entrée [IRQB](pin:core.w65c02s/4), tant que l'indicateur I est à 0, et l'instruction `BRK` |

Une mémoire qui ne répond rien sur le bus de données donne au processeur ce que portent les lignes flottantes : du
bruit, si bien qu'un reset sans mémoire l'envoie à une adresse quelconque. Si un [W65C22](part:core.w65c22) est sur le
bus, les lignes ne flottent pas tout à fait : la puce maintient le dernier octet que le bus a porté, et le processeur lit
celui-là.

## Sorties d'état

- [SYNC](pin:core.w65c02s/7) est haut pendant que le processeur lit le premier octet d'une instruction.
- [VPB](pin:core.w65c02s/1) est bas pendant qu'il lit un vecteur d'interruption ou de reset.
- [MLB](pin:core.w65c02s/5) est bas pendant les instructions de lecture-modification-écriture.
- La broche 35 n'est pas connectée.

## Registres

| Registre | Largeur | Rôle |
|---|---|---|
| A | 8 bits | Accumulateur |
| X, Y | 8 bits | Registres d'index |
| S | 8 bits | Pointeur de pile, la pile vit en page 1 : `$0100` à `$01FF` |
| PC | 16 bits | Compteur ordinal |
| P | 8 bits | Indicateurs d'état : `N V - B D I Z C` |

La pile descend : `JSR` et les interruptions y empilent l'adresse de retour, donc la mémoire de `$0100` à `$01FF` doit
être de la RAM avant qu'une sous-routine puisse revenir. S n'a aucune valeur particulière après un reset : fixez-le
d'abord, avec `LDX #$FF` puis `TXS`.

La feuille des opcodes liste les instructions et les cycles de chacune : `NOP`, `$EA`, en prend 2.
