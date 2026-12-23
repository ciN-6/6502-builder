# AS6C62256

L'AS6C62256 est une RAM statique de 256 Kbit : 32 768 octets de mémoire qu'on peut lire et écrire à tout moment.
Contrairement à l'[EEPROM](part:core.at28c256), elle oublie tout quand le courant est coupé. C'est la RAM de votre
ordinateur : la pile y vit.

```pinout core.as6c62256
```

## Alimentation

[VCC](pin:core.as6c62256/28) reçoit +5 V et [VSS](pin:core.as6c62256/14) la masse. Sans alimentation, ses broches de
données lâchent le bus.

## Adresses et données

- **Adresses** : `A0` à `A14`, 15 lignes, qui choisissent un des 32 768 octets. Le `A15` du processeur n'en fait pas
  partie : c'est une des lignes qui disent à la puce quand répondre.
- **Données** : `DQ0` à `DQ7`. La puce les pilote pour montrer l'octet qu'elle lit, ou prend l'octet qu'on lui donne à
  écrire.

Une puce coûte {core.as6c62256.price}.

## Les trois commandes

Toutes sont actives à l'état bas. La fiche appelle la première `CE` ; la vidéo du montage l'appelle `CS`, pour
« chip select ». C'est la même broche, [CE](pin:core.as6c62256/20).

| [CE](pin:core.as6c62256/20) | [OE](pin:core.as6c62256/22) | [WE](pin:core.as6c62256/27) | Ce que fait la puce |
|---|---|---|---|
| bas | bas | haut | Lit : pilote l'octet de l'adresse sur DQ0 à DQ7 |
| bas | indifférent | bas | Écrit : prend l'octet présent sur DQ0 à DQ7 et le garde à l'adresse ; ses sorties lâchent |
| haut | indifférent | indifférent | Non sélectionnée : lâche le bus de données |
| bas | haut | haut | Sortie coupée : lâche le bus de données |

Une écriture dure tant que CE et WE sont bas, quel que soit OE. Dans le jeu, l'octet du bus entre aussitôt à l'adresse,
suit chacun de ses changements, et si l'adresse change pendant l'écriture, la nouvelle adresse est écrite aussi. La
puce veut une adresse stable pendant toute l'écriture : c'est pourquoi l'horloge entre dans CE, qui tient la puce
tranquille pendant que l'adresse change.

Si l'une des trois commandes n'a aucun niveau, ni la lecture ni l'écriture n'en dépendent : la puce ne fait rien. OE ne
compte pas pour une écriture. Si une ligne d'adresse ou de donnée n'a aucun niveau pendant une écriture, chaque bit
douteux est tiré du Seed, et l'octet va à une seule adresse, peut-être la mauvaise. Si une ligne d'adresse n'a aucun
niveau pendant une lecture, les broches de données n'en ont pas non plus.

## Le même brochage que l'EEPROM

L'AS6C62256 a les mêmes 28 broches que l'[AT28C256](part:core.at28c256), aux mêmes places, et le même boîtier large :
A0 à A14, les broches de données, CE, OE et WE portent les mêmes numéros. Seuls changent les noms des broches de
données et de la masse : `DQ0` à `DQ7` et `VSS` ici, `I/O0` à `I/O7` et `GND` là-bas. Reliez WE à la ligne R/W du
processeur, et non au haut comme pour la ROM.

## N'importe quoi à l'allumage

La puce ne garde rien d'elle-même. Chaque fois qu'elle reçoit son alimentation, même si seul son fil VCC a été débranché
puis rebranché, ses 32 768 octets valent n'importe quoi, et ils sont perdus à la coupure. Ils ne font pas partie de
votre montage et le jeu ne les sauvegarde pas : un programme qui compte sur un zéro se trompera, celui qui écrit avant
de lire non.

## Temps

| Quoi | Valeur |
|---|---|
| Temps d'accès | 55 ns au plus |
| Adresse stable pendant une écriture | Au moins 50 ns avant la fin |
| Largeur de l'impulsion d'écriture | Au moins 45 ns |

## Ce que le jeu ne simule pas

- Le temps : la puce répond et écrit aussitôt, sans délai. Aux vitesses du jeu, 55 ns ne sont jamais une limite.
- Une vraie puce peut écrire un octet parasite si l'adresse bouge pendant que CE et WE sont bas. Dans le jeu, la puce
  écrit ce qu'elle voit, et le processeur du jeu change toute son adresse d'un coup, si bien que la puce ne voit jamais
  d'adresse de passage : un montage sans l'horloge dans CE marche, là où une vraie carte pourrait échouer.
- Le courant consommé, le bruit, et la tension de conservation des données de la vraie puce.
