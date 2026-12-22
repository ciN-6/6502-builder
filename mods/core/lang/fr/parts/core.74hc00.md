# 74HC00

Le 74HC00 contient quatre portes NON-ET (NAND) indépendantes à deux entrées, dans un boîtier de 14 broches. C'est la
colle de l'ordinateur : quelques portes suffisent à dire à chaque composant quelles adresses sont les siennes.

```pinout core.74hc00
```

## Alimentation

[VCC](pin:core.74hc00/14) reçoit +5 V et [GND](pin:core.74hc00/7) la masse. Sans alimentation, les sorties lâchent.

## Les portes

Chaque porte a deux entrées, `A` et `B`, et une sortie, `Y`. La sortie n'est basse que si les deux entrées sont hautes :

| A | B | Y |
|---|---|---|
| bas | bas | haut |
| bas | haut | haut |
| haut | bas | haut |
| haut | haut | bas |

| Porte | A | B | Y |
|---|---|---|---|
| 1 | [1A](pin:core.74hc00/1) | [1B](pin:core.74hc00/2) | [1Y](pin:core.74hc00/3) |
| 2 | [2A](pin:core.74hc00/4) | [2B](pin:core.74hc00/5) | [2Y](pin:core.74hc00/6) |
| 3 | [3A](pin:core.74hc00/9) | [3B](pin:core.74hc00/10) | [3Y](pin:core.74hc00/8) |
| 4 | [4A](pin:core.74hc00/12) | [4B](pin:core.74hc00/13) | [4Y](pin:core.74hc00/11) |

## Une porte en inverseur

Reliez les deux entrées d'une porte au même signal : la sortie en est l'opposé. A15 sur [4A](pin:core.74hc00/12) et
[4B](pin:core.74hc00/13) donne, sur [4Y](pin:core.74hc00/11), une ligne basse quand A15 est haut.

## Règles à respecter

- **Ne laissez jamais une entrée flotter.** Une entrée flottante lit du bruit, et la sortie qu'elle pilote aussi.
  Reliez au haut les entrées d'une porte que vous n'utilisez pas.
- Les sorties sont fortes : elles imposent la ligne au haut ou au bas, elles ne la lâchent pas.
- Les entrées basculent vers la moitié de l'alimentation : sous environ 1,35 V une ligne se lit basse, au-dessus
  d'environ 3,15 V elle se lit haute sous 5 V. Un signal entre les deux est du bruit pour la porte.
- Elle répond en une dizaine de ns. Le jeu ne donne aucun délai aux portes.
