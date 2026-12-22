# 74HC1G00

Le 74HC1G00 est une seule porte NON-ET (NAND) à deux entrées. La vraie puce est minuscule ; ici elle est sur un
adaptateur à 6 broches posé à cheval sur la rainure, comme un DIP étroit. Une porte suffit pour inverser un signal ou
pour décoder une seule ligne d'adresse.

```pinout core.74hc1g00
```

L'ordre des broches suit la fiche Nexperia du 74HC1G00. La place de NC et de VCC est celle d'un adaptateur SOT-23
vers DIP.

## Alimentation

[VCC](pin:core.74hc1g00/6) reçoit +5 V et [GND](pin:core.74hc1g00/3) la masse. Sans alimentation, la sortie lâche.
[NC](pin:core.74hc1g00/5) n'est reliée à rien dans le composant.

## La porte

La porte a deux entrées, [A](pin:core.74hc1g00/2) et [B](pin:core.74hc1g00/1), et une sortie,
[Y](pin:core.74hc1g00/4). La sortie n'est basse que si les deux entrées sont hautes :

| A | B | Y |
|---|---|---|
| bas | bas | haut |
| bas | haut | haut |
| haut | bas | haut |
| haut | haut | bas |

## La porte en inverseur

Reliez les deux entrées au même signal : la sortie en est l'opposé. A15 sur [A](pin:core.74hc1g00/2) et
[B](pin:core.74hc1g00/1) donne, sur [Y](pin:core.74hc1g00/4), une ligne basse quand A15 est haut.

## Règles à respecter

- **Ne laissez jamais une entrée flotter.** Une entrée flottante lit du bruit, et la sortie qu'elle pilote aussi.
- La sortie est forte : elle impose la ligne au haut ou au bas, elle ne la lâche pas.
- Les entrées basculent vers la moitié de l'alimentation : sous environ 1,35 V une ligne se lit basse, au-dessus
  d'environ 3,15 V elle se lit haute sous 5 V. Un signal entre les deux est du bruit pour la porte.
- Elle répond en une dizaine de ns. Le jeu ne donne aucun délai à la porte.
