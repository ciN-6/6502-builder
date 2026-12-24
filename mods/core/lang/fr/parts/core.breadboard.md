# Plaque d'essai

La plaque sur laquelle on monte le circuit. Les puces, les résistances et les fils s'enfichent dans ses trous, sans
soudure. Sous le plastique, des bandes de métal relient les trous : c'est ce qui fait un circuit.

## Strips et rails

- Chaque **colonne** a deux **strips**, une au-dessus de la rainure centrale et une en dessous. Les trous d'une strip
  sont reliés ; les deux strips d'une colonne ne le sont pas. Une puce enjambe la rainure, si bien que chacune de ses
  broches a sa propre strip.
- Les quatre **rails**, deux le long de chaque grand bord, sont de longues bandes de 50 trous. Le rouge est pour le
  **+**, le bleu pour le **−** : on y câble l'alimentation, et chaque puce y prend son courant.

## Modèles

| Modèle | Trous par strip | Alimentation | Prix |
|---|---|---|---|
| {core.breadboard.grade.standard.name} | 5 (rangées a à e, f à j) | Aucune : vous câblez un [module d'alimentation](part:core.power-module) à ses rails | {core.breadboard.grade.standard.price} |
| {core.breadboard.grade.powered.name} | 6 (rangées a à f, g à l) | Ses rails **+** sont tenus à 5 V et ses rails **−** à la masse tant que l'établi est sous tension | {core.breadboard.grade.powered.price} |

La plaque alimentée est sa propre alimentation, elle n'a donc pas besoin de module d'alimentation : reliez les broches
d'alimentation d'une puce à ses rails. Ses rails portent `+5V` et `GND`, et elle n'a pas d'interrupteur : ils sont sous
tension tant que l'établi l'est. Elle est plus haute de deux rangées, et une puce enjambe sa rainure entre les rangées f
et g. Relier un rail **+** à un rail **−** court-circuite l'alimentation, sur les deux modèles. La plaque alimentée est en
vente une fois {core.hard-wired-nop.name} terminée, quand vous aurez câblé une alimentation à la main.

Les deux comptent comme une plaque d'essai partout où une tech en demande une.

## Ce qui grille l'alimentation

L'alimentation de la plaque alimentée tient 1 A. Relier un de ses rails **+** à un rail **−** de la même plaque, ou à la
masse d'une autre alimentation comme un [module d'alimentation](part:core.power-module), la court-circuite : elle débite
alors 3 A et **grille au bout d'une demi-seconde**. Pendant ce temps, les puces de ces rails perdent leur alimentation,
sans être abîmées. Une alimentation grillée ne tient plus ses rails à aucun niveau : la plaque devient une plaque
ordinaire, toujours câblée de la même façon à l'intérieur, qu'un module d'alimentation peut alimenter. Elle compte quand
même comme grillée : elle est marquée, et perdue si vous la retirez. Deux plaques alimentées reliées **+** à **+** et
**−** à **−** ne risquent rien.
