# Écran LCD 8×2

Un petit afficheur de caractères : deux rangées de 8 caractères, chacun une grille de 5 × 8 points, derrière un
rétroéclairage jaune-vert. Il suit le Newhaven NHD-0208BZ-FL-YBW et est piloté par un contrôleur ST7066U, cousin du
classique HD44780, le même que celui de l'[écran LCD 8×1](part:core.lcd-8x1) : un programme écrit pour le 8×1 y tourne tel
quel, avec les mêmes fils. Il coûte {core.lcd-8x2.price}. On l'écrit octet par octet sur huit lignes de données, et il se
souvient de ce qu'il montre.

La carte mesure 58 × 32 mm. Son connecteur est une barrette 2 × 7 de trous à gauche de l'écran : c'est un **connecteur
déporté** sur lequel on branche des fils comme sur l'Arduino, pas des broches à enfoncer dans une plaque d'essai. Le
rétroéclairage a ses deux pastilles à lui, au bord droit de la carte, nommées **A** et **K** dessus. Les autres broches ne
sont pas nommées sur la carte ; les voici.

## Broches

| Broche | Nom | Rôle |
|---|---|---|
| [1](pin:core.lcd-8x2/1) | VSS | Masse |
| [2](pin:core.lcd-8x2/2) | VDD | +5 V |
| [3](pin:core.lcd-8x2/3) | V0 | Contraste : voir plus bas |
| [4](pin:core.lcd-8x2/4) | RS | 0 : une instruction. 1 : un caractère |
| [5](pin:core.lcd-8x2/5) | R/W | 0 : vous écrivez. 1 : vous lisez |
| [6](pin:core.lcd-8x2/6) | E | Enable : l'impulsion qui lui fait prendre l'octet |
| [7](pin:core.lcd-8x2/7) à [14](pin:core.lcd-8x2/14) | DB0 à DB7 | L'octet de données |
| [15](pin:core.lcd-8x2/15) | A | Anode du rétroéclairage : le courant entre ici |
| [16](pin:core.lcd-8x2/16) | K | Cathode du rétroéclairage : le courant sort ici |

Une ligne laissée en l'air lit 1 sur RS, R/W et DB0 à DB7. E est maintenue à 0 : oubliez son fil et l'écran ne fait
simplement rien.

## Lui parler

L'écran prend un octet sur le **front descendant de E**. Placez RS et R/W, l'octet sur DB0 à DB7, montez E puis
redescendez-la. Avec R/W à 1, l'octet sort de l'écran tant que E est haute : avec RS à 0, c'est le drapeau d'occupation
sur DB7 et le compteur d'adresse sur DB6 à DB0 ; avec RS à 1, l'octet de mémoire à l'adresse du compteur.

## Mode 4 bits

Après un « function set » avec DL = 0, seules DB4 à DB7 servent. Un octet prend deux impulsions de E, les quatre bits de
poids fort d'abord. La première impulsion après un « function set » est toujours une moitié haute, et une impulsion que
l'écran ignore (parce qu'il est occupé) emporte sa moitié avec elle : les deux moitiés ne s'accorderaient plus, alors
attendez le drapeau d'occupation entre deux octets.

## Combien de temps ça prend

| Quoi | Occupé pendant |
|---|---|
| Mise sous tension | 40 ms. Rien n'est pris avant |
| Effacement, retour au début | 1,52 ms |
| Tout le reste : une instruction, un caractère écrit ou lu | 37 µs |

Tant qu'il est occupé, le **drapeau d'occupation** (DB7 quand vous lisez avec RS à 0) vaut 1, et un octet que vous écrivez
est perdu, en entier, sans message. Lire la mémoire pendant ce temps donne `$FF` et ne déplace rien.

## Instructions

RS = 0. La première ligne dont les bits de poids fort correspondent est l'instruction ; les bits de poids faible en sont
les options.

| Code | Instruction | Options |
|---|---|---|
| `$01` | Effacer l'écran | Remplit la mémoire d'espaces, adresse 0, incrément |
| `$02` | Retour au début | Adresse 0, affichage revenu à sa première position |
| `$04`+ | Mode d'entrée | `I/D` (bit 1) : 1 augmente l'adresse après chaque octet, 0 la diminue. `S` (bit 0) : 1 décale l'affichage à chaque caractère écrit |
| `$08`+ | Commande d'affichage | `D` (bit 2) : écran allumé. `C` (bit 1) : curseur souligné. `B` (bit 0) : case clignotante |
| `$10`+ | Décalage du curseur ou de l'écran | `S/C` (bit 3) : 1 décale l'écran, 0 déplace le curseur. `R/L` (bit 2) : 1 à droite, 0 à gauche |
| `$20`+ | Function set | `DL` (bit 4) : 1 pour 8 bits, 0 pour 4 bits. `N` (bit 3) : 1 pour deux lignes, 0 pour une. `F` (bit 2) : police 5 × 11, acceptée et dessinée en 5 × 8 |
| `$40`+ | Adresse CGRAM | 6 bits de poids faible : l'adresse dans la CGRAM |
| `$80`+ | Adresse DDRAM | 7 bits de poids faible : l'adresse dans la mémoire d'affichage |

À la mise sous tension, l'écran est éteint, effacé, 8 bits, une ligne, incrément, sans décalage. Sa première instruction
doit venir après les 40 ms : un bon début est `$30` (8 bits, une ligne), `$0C` (écran allumé) et `$06` (incrément), puis
`$01`. Pour les deux rangées, `$38` (8 bits, deux lignes) remplace `$30`.

## Mémoire

L'écran garde 80 caractères en **DDRAM**. Ce que veut dire un code de caractère est dans la table de la ROM de
caractères, et les 8 premiers codes (`$00` à `$07`, lus aussi à `$08` à `$0F`) sont à vous, dans la CGRAM. Les cases de l'écran
montrent 8 caractères consécutifs de chaque ligne, à partir de la position de l'affichage (0 tant que vous ne le décalez
pas).

| N | Adresse DDRAM | Ce qu'elle contient |
|---|---|---|
| 0 | `$00` à `$4F` | Une ligne de 80 caractères. L'écran en montre 8, sur sa première rangée ; la seconde reste vide |
| 1 | `$00` à `$27` | La première ligne, 40 caractères : la première rangée en montre 8 |
| 1 | `$40` à `$67` | La seconde ligne, 40 caractères : la seconde rangée en montre 8 |

Avec N = 1, le compteur d'adresse passe d'une ligne à l'autre : après `$27` vient `$40`, après `$67` vient `$00`, et
l'inverse quand il descend. `$C0` (adresse `$40`) place la suite sur la seconde rangée. Avec N = 0 (`$30`), la seconde
rangée reste vide, quoi que vous écriviez. Une adresse sans mémoire derrière elle lit `$FF` et ne prend aucune écriture.
Décaler l'affichage fait glisser les deux rangées ensemble le long de leurs lignes, et « retour au début » les ramène.

Le curseur est à l'adresse du compteur. Si le compteur est hors des cases visibles, aucun curseur n'est dessiné.

## Vos propres caractères : la CGRAM

La CGRAM contient 8 caractères de 8 rangées, 5 points par rangée (bits 4 à 0, le bit 4 étant le point le plus à gauche),
soit 64 octets. Fixez l'adresse avec `$40`, puis écrivez les 8 rangées du premier caractère, puis les 8 du suivant. Un
octet écrit dans la CGRAM ne garde que ses 5 bits de poids faible. Écrivez le code `$00` à `$07` dans la DDRAM pour
l'afficher. À la mise en route, la CGRAM contient du bruit, pas des zéros : dessinez vos caractères avant de vous en
servir.

La ROM de caractères contient le bloc ASCII imprimable `$20` à `$7F`, avec le symbole yen en `$5C` et des flèches en `$7E`
et `$7F`. Le bloc à partir de `$A0` (katakana, lettres grecques et symboles de la vraie puce) n'est pas dessiné dans cette
version : ces codes donnent une case vide.

## Contraste

La broche [V0](pin:core.lcd-8x2/3) règle le contraste, qui est la tension **VDD − V0**. À l'intérieur du module, V0 est
reliée à VDD par une échelle de 11 kΩ : laissée en l'air, V0 est à 5 V, le contraste est nul et l'écran est vide. Tirez V0
vers la masse et le contraste monte.

| VDD − V0 | Ce que l'on voit |
|---|---|
| 3,8 V ou moins | Rien |
| 4,2 V | Pâle mais lisible |
| 4,4 V | Idéal |
| 4,6 V | Les cases éteintes commencent à se voir |
| 5,0 V | Des rectangles sombres, sur les lignes que l'écran balaie |

Entre ces repères, l'écran passe sans à-coup d'un aspect à l'autre. Un écran éteint, ou pas encore initialisé, ne montre
que les rectangles de la première rangée aux contrastes les plus forts : tourner le bouton change déjà l'écran avant
qu'aucun programme ne tourne.

Avec le [potentiomètre](part:core.potentiometer-10k) :

- **Deux fils** : la broche 1 à la masse, le curseur (broche 2) sur V0, la broche 3 laissée seule. Le contraste vaut 5 V
  avec le bouton à 0 et baisse quand vous le tournez. Lisible (4,2 V à 4,6 V) seulement entre environ 27° et 58° : une
  plage de 31°.
- **Trois fils** : la broche 1 à la masse, la broche 3 au +5 V, le curseur sur V0. L'échelle pèse sur le curseur, et la
  plage lisible se réduit à environ 14°, de 13° à 26°. C'est plus fin, mais plus dur à trouver.

Ses points arrivent en 150 ms et partent en 200 ms : un changement rapide laisse une traîne un instant, qui est celle de
l'écran, pas celle de votre programme.

## Rétroéclairage

Derrière la vitre, un rétroéclairage jaune-vert, alimenté par ses deux pastilles, [A](pin:core.lcd-8x2/15) et
[K](pin:core.lcd-8x2/16). C'est une diode : le courant va de A vers K, et rien ne passe dans l'autre sens. Elle conduit à
partir de **3,8 V**, avec 5 Ω à l'intérieur. La fiche demande 60 mA et donne 90 mA au maximum. **Le module n'a aucune
résistance pour elle** : vous en mettez une en série, ou vous la grillez.

| Ce que vous branchez | Courant | Ce que l'on voit |
|---|---|---|
| Rien | 0 | Une vitre vert olive terne, le texte restant lisible |
| 5 V, puis 220 Ω ([résistance](part:core.resistor-220)), vers la masse | environ 5 mA | La vitre à peine plus claire |
| 5 V, puis 15 Ω ([résistance](part:core.resistor-15)), vers la masse | environ 60 mA | Jaune-vert vif, avec un léger halo |
| 5 V sur A, K à la masse, rien entre les deux | 240 mA | Presque blanc, un large halo : elle est en train de griller |
| Dans l'autre sens | 0 | Rien |

Au-delà de 90 mA le rétroéclairage se surcharge : plus on dépasse, plus vite. À 240 mA, il grille en 0,6 s. D'abord un
nuage de fumée, puis l'annonce. Un rétroéclairage grillé le reste jusqu'au remplacement du module : la vitre redevient
vert olive terne et une **tache sombre** reste au bord droit de l'écran, du côté de A et K. Elle ne cache aucun texte. Seul
le rétroéclairage est mort : l'écran garde ce qu'il montre, obéit toujours à votre programme et reste lisible, sans
lumière.
