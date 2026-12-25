# Oscillateur à quartz 1 MHz

Un boîtier métallique qui renferme un quartz et ce qui le fait osciller. Alimenté, il donne une horloge d'exactement
1 MHz, un signal carré, haut la moitié du temps et bas l'autre moitié. Il n'y a rien à régler : ni bouton rotatif, ni
bouton de pas.

```pinout core.crystal-oscillator-1mhz
```

## Brochage

Le boîtier a quatre pattes, aux quatre coins d'un DIP de 14 broches, et garde les numéros de ce format. Le point sur
le boîtier repère la patte 1.

- [1](pin:core.crystal-oscillator-1mhz/1) : reliée à rien à l'intérieur.
- [GND](pin:core.crystal-oscillator-1mhz/7) : la masse.
- [OUT](pin:core.crystal-oscillator-1mhz/8) : l'horloge.
- [VCC](pin:core.crystal-oscillator-1mhz/14) : le +5 V.

Sans sa masse ou sans son +5 V, pas d'horloge, et OUT reste en l'air.

## Signal

| Grandeur | Valeur |
|---|---|
| Fréquence | 1 MHz, une période de 1000 ns |
| Temps de montée et de descente | 3 ns |
| Résistance de sortie | 70 Ω |

## L'utiliser

Posez-le à cheval sur la rainure et reliez OUT à la broche [PHI2](pin:core.w65c02s/37) du processeur, et au PHI2 du
[65C22](part:core.w65c22) s'il y en a un.

**Gardez le fil d'horloge court.** Des fronts de 3 ns sont bien plus raides que ceux du
[module d'horloge](part:core.clock-module) : au bout d'un long fil, la tension dépasse puis oscille avant de se
stabiliser, et une oscillation assez profonde compte comme un front d'horloge de plus.
