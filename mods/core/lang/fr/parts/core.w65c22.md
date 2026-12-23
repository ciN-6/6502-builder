# W65C22

Le W65C22 est l'adaptateur d'interface polyvalent de WDC, le VIA : deux ports de 8 bits que le processeur pilote comme
de la mémoire, plus des temporisateurs, un registre à décalage et des interruptions. C'est par lui que le processeur
atteint l'extérieur : LED, écran LCD, clavier.

```pinout core.w65c22
```

## Alimentation

[VDD](pin:core.w65c22/20) reçoit +5 V et [VSS](pin:core.w65c22/1) la masse.

## Parler au processeur

- **Données** : [D0](pin:core.w65c22/33) à [D7](pin:core.w65c22/26), le bus de données du processeur.
- [R/WB](pin:core.w65c22/22) est le R/W du processeur : haut pour lire un registre, bas pour l'écrire.
- [PHI2](pin:core.w65c22/25) est l'horloge. La puce répond à une lecture pendant que PHI2 est haut, et prend une
  écriture sur son front descendant.
- [RESB](pin:core.w65c22/34), à l'état bas, vide tous les registres des ports : toutes les lignes deviennent des entrées.
- **Sélections de puce** : la puce ne répond que si [CS1](pin:core.w65c22/24) est haut et [CS2B](pin:core.w65c22/23)
  bas. Décodez un bloc d'adresses avec elles.
- **Sélection de registre** : [RS0](pin:core.w65c22/38) à [RS3](pin:core.w65c22/35) choisissent le registre. Reliez-les à A0 à A3.

## Les registres

Avec le VIA en `$6000`, un registre est à `$6000` plus son numéro :

| RS3-RS0 | Adresse | Nom | Ce que c'est |
|---|---|---|---|
| 0 | `$6000` | ORB / IRB | Port B : écrire les lignes de sortie, lire les broches |
| 1 | `$6001` | ORA / IRA | Port A : écrire les lignes de sortie, lire les broches |
| 2 | `$6002` | DDRB | Sens de chaque ligne du port B : 1 est une sortie, 0 une entrée |
| 3 | `$6003` | DDRA | Sens de chaque ligne du port A : 1 est une sortie, 0 une entrée |
| 4-5 | `$6004`, `$6005` | T1C | Compteur du temporisateur 1, poids faible et fort |
| 6-7 | `$6006`, `$6007` | T1L | Verrou du temporisateur 1, poids faible et fort |
| 8-9 | `$6008`, `$6009` | T2C | Compteur du temporisateur 2, poids faible et fort |
| 10 | `$600A` | SR | Registre à décalage |
| 11 | `$600B` | ACR | Commande auxiliaire |
| 12 | `$600C` | PCR | Commande des périphériques : réaction de CA1, CA2, CB1 et CB2 |
| 13 | `$600D` | IFR | Indicateurs d'interruption |
| 14 | `$600E` | IER | Autorisation des interruptions |
| 15 | `$600F` | ORA / IRA | Port A sans poignée de main |

Dans cette version du jeu, les quatre registres de ports fonctionnent : ORB, ORA, DDRB et DDRA. Les autres lisent `$00`
et ignorent ce que vous écrivez ; ils arrivent avec les techs qui en ont besoin.

## Les ports

Le port A va de [PA0](pin:core.w65c22/2) à [PA7](pin:core.w65c22/9), le port B de [PB0](pin:core.w65c22/10) à
[PB7](pin:core.w65c22/17). Chaque ligne se règle seule par son bit du registre de direction :

- Bit du DDR à **1** : la ligne est une sortie, et montre le niveau de son bit du registre de sortie.
- Bit du DDR à **0** : la ligne est une entrée, et le registre lit le niveau sur la broche.

Un reset vide tous les DDR : toutes les lignes démarrent en entrée. Pour allumer huit LED sur le port B, écrivez `$FF` en
`$6002`, puis un motif en `$6000` : `$55` allume une LED sur deux, `$AA` les autres.

## Interruptions et lignes de contrôle

[CA1](pin:core.w65c22/40), [CA2](pin:core.w65c22/39), [CB1](pin:core.w65c22/18) et [CB2](pin:core.w65c22/19) sont
les lignes de contrôle. [IRQB](pin:core.w65c22/21) est la demande d'interruption, à drain ouvert : reliez-la à l'IRQB du
processeur avec un rappel au haut. Ces lignes viennent avec les techs d'interruptions : ici, elles sont dessinées et pas
encore simulées.

## Le bus de données quand personne ne le pilote

Quand aucune puce ne pilote le bus de données, celle-ci ne le lâche pas : alimentée, elle maintient chaque ligne de
[D0](pin:core.w65c22/33) à [D7](pin:core.w65c22/26) au dernier niveau qu'elle y a vu, sélectionnée ou non, aussi
longtemps que dure l'attente et même horloge arrêtée. Toute puce qui pilote la ligne l'emporte, et la ligne garde alors
le niveau qu'elle y a laissé. Une résistance sur la ligne l'emporte aussi, car le maintien est faible. Les autres
broches ne retiennent rien : un [RESB](pin:core.w65c22/34) ou un [CS2B](pin:core.w65c22/23) laissé en l'air reste
instable.

Ne comptez pas sur cet octet : c'est seulement ce que le dernier cycle a laissé, pas une donnée. Le processeur qui lit
une mémoire qui ne répond pas reçoit cet octet, rien de plus. À la mise sous tension, chaque ligne prend un niveau au
hasard, gardé jusqu'à ce que quelque chose la pilote.

À la mise sous tension, les registres ont des valeurs aléatoires jusqu'au premier reset : réinitialisez la puce avant de
vous fier à un port.
