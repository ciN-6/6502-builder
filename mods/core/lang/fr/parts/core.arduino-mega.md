# Arduino Mega

Un instrument pour l'établi, pas un composant de votre ordinateur : un Arduino Mega qui exécute un seul programme fixe,
le **moniteur de bus**. Il coûte {core.arduino-mega.price}. Il surveille les bus de votre montage et écrit une ligne par
impulsion d'horloge, pour que vous voyiez ce que fait le processeur cycle par cycle.

Il est alimenté par son câble USB dès que l'établi est sous tension. Ses broches sont des entrées : il ne fait qu'écouter,
il ne pilote rien.

## Ce qu'il lit

À chaque front montant de l'horloge sur la [broche 2](pin:core.arduino-mega/2), le programme lit :

| Signal | Broches | Ordre |
|---|---|---|
| Horloge | [2](pin:core.arduino-mega/2) | Là où la lecture démarre |
| R/W | [3](pin:core.arduino-mega/3) | 1 pour une lecture, 0 pour une écriture |
| Adresses, 16 lignes | Les broches paires 22 à 52 | A15 sur la broche 22, jusqu'à A0 sur la broche 52 |
| Données, 8 lignes | Les broches impaires 39 à 53 | D7 sur la broche 39, jusqu'à D0 sur la broche 53 |

Chaque cycle donne une ligne : l'adresse, la donnée, et `r` pour une lecture ou `W` pour une écriture. Les 64 derniers
cycles sont gardés.

## Vitesse

Lire un cycle prend 100 µs au programme : il suit donc une horloge jusqu'à environ 10 kHz. Pendant qu'il lit, il ignore
l'horloge et ne regarde plus ses broches : chaque ligne écrite est entière, prise à un seul front montant. Au-delà, il
manque des cycles, et la Console dit combien entre deux lignes. À 1 MHz, il lit environ un cycle sur 100.

## Masse

Une de ses broches [GND](pin:core.arduino-mega/74) doit aller au rail de masse de votre montage. Sans elle, l'Arduino n'a
rien pour mesurer vos niveaux : chaque ligne qu'il lit est du bruit, bien que l'horloge arrive toujours. Une ligne que
vous n'avez pas reliée lit du bruit aussi.

Les autres broches ne servent à rien avec ce programme.
